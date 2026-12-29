using System.Buffers.Binary;
using System.Text.RegularExpressions;
using SkiaSharp;

namespace SetupZone.Services;

public class ProductImageStore(IWebHostEnvironment environment)
{
    private const int MaxFileBytes = 4 * 1024 * 1024;
    private const RegexOptions NameOptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private readonly string directory = Path.Combine(environment.WebRootPath, "images");

    public async Task<string> SaveAsync(IFormFile file)
    {
        if (file.Length is <= 0 or > MaxFileBytes)
            throw new InvalidDataException("Choose a non-empty image up to 4 MB.");

        const string validName = @"\A[\p{L}\p{Nd}_-][\p{L}\p{Nd} _()-]{0,114}\.(png|jpg|jpeg|webp)\z";
        const string reservedName = @"\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9]) *\.";
        if (!Regex.IsMatch(file.FileName, validName, NameOptions) || Regex.IsMatch(file.FileName, reservedName, NameOptions))
            throw new InvalidDataException("Use a short, simple filename with one PNG, JPG, JPEG or WebP extension.");

        var (format, contentType) = Path.GetExtension(file.FileName).ToLowerInvariant() switch
        {
            ".png" => (SKEncodedImageFormat.Png, "image/png"),
            ".webp" => (SKEncodedImageFormat.Webp, "image/webp"),
            _ => (SKEncodedImageFormat.Jpeg, "image/jpeg")
        };
        if (!string.Equals(file.ContentType, contentType, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The image type must match its filename.");

        using var encoded = new MemoryStream();
        try
        {
            var data = new byte[(int)file.Length];
            await using var input = file.OpenReadStream();
            await input.ReadExactlyAsync(data);
            EncodeImage(data, format, encoded);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException or OverflowException)
        {
            throw new InvalidDataException("The image could not be read. Choose a valid PNG, JPEG or WebP file.", ex);
        }

        var name = $"upload-{Guid.NewGuid():N}.webp";
        var path = "/images/" + name;
        var created = false;
        try
        {
            await using var output = new FileStream(Path.Combine(directory, name), FileMode.CreateNew, FileAccess.Write);
            created = true;
            encoded.Position = 0;
            await encoded.CopyToAsync(output);
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (created) DeleteUpload(path);
            throw new InvalidDataException("The image could not be saved. Please try again.", ex);
        }
    }

    private static void EncodeImage(byte[] data, SKEncodedImageFormat format, Stream output)
    {
        if (!HasCompleteContainer(data, format))
            throw new InvalidDataException("The image is incomplete or has the wrong format.");

        using var source = SKData.CreateCopy(data);
        using var codec = SKCodec.Create(source);
        if (codec is null || codec.EncodedFormat != format)
            throw new InvalidDataException("The image contents must match its filename.");

        // Inspect the dimensions and frames before allocating a bitmap.
        var info = codec.Info;
        if (info.Width is <= 0 or > 4096 || info.Height is <= 0 or > 4096)
            throw new InvalidDataException("Choose an image up to 4096 × 4096 pixels.");
        // Static formats can report zero animation frames.
        if (codec.FrameCount > 1 || HasAnimationHeader(data, format))
            throw new InvalidDataException("Choose a still image without animation.");

        using var image = new SKBitmap(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        if (codec.GetPixels(image.Info, image.GetPixels()) != SKCodecResult.Success)
            throw new InvalidDataException("The image is damaged or incomplete.");

        // Only freshly encoded pixels are published. The original filename and metadata stay out of the store.
        if (!image.Encode(output, SKEncodedImageFormat.Webp, 90))
            throw new InvalidDataException("Could not convert the image to WebP. Try another image.");
    }

    // Some decoders can recover pixels from a truncated image. Require the file ending as well.
    private static bool HasCompleteContainer(ReadOnlySpan<byte> data, SKEncodedImageFormat format) =>
        data.Length >= 12 && (format switch
        {
            SKEncodedImageFormat.Jpeg => data[0] == 0xff && data[1] == 0xd8 && data[^2] == 0xff && data[^1] == 0xd9,
            SKEncodedImageFormat.Png => data[0] == 0x89 && data[1..].StartsWith("PNG\r\n\u001a\n"u8)
                && data.EndsWith(new byte[] { 0, 0, 0, 0, 0x49, 0x45, 0x4e, 0x44, 0xae, 0x42, 0x60, 0x82 }),
            SKEncodedImageFormat.Webp => data.StartsWith("RIFF"u8) && data[8..].StartsWith("WEBP"u8)
                && BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) == data.Length - 8,
            _ => false
        });

    // An animated container may have only one frame. Check the WebP flag and PNG animation control chunk.
    private static bool HasAnimationHeader(ReadOnlySpan<byte> data, SKEncodedImageFormat format)
    {
        if (format == SKEncodedImageFormat.Webp)
            return data.Length > 20 && data[12..].StartsWith("VP8X"u8) && (data[20] & 2) != 0;
        if (format != SKEncodedImageFormat.Png) return false;

        var chunks = data[8..];
        while (chunks.Length >= 12)
        {
            if (chunks[4..].StartsWith("acTL"u8)) return true;
            if (chunks[4..].StartsWith("IDAT"u8)) return false;
            var size = BinaryPrimitives.ReadUInt32BigEndian(chunks);
            if (size > chunks.Length - 12) throw new InvalidDataException("The PNG image is incomplete.");
            chunks = chunks[((int)size + 12)..];
        }
        return false;
    }

    public void DeleteUpload(string path)
    {
        if (Regex.IsMatch(path, @"\A/images/upload-[0-9a-f]{32}\.webp\z"))
            File.Delete(Path.Combine(directory, Path.GetFileName(path)));
    }
}
