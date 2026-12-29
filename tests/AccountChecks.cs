#:property PublishAot=false
#:project ../src/SetupZone/SetupZone.csproj
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using SetupZone.Data;
using SetupZone.Models;

// Run from the project root. No connection string, accounts or port from the main shop are reused.
var name = $"SetupZoneQaAccounts_{Guid.NewGuid():N}";
var connection = $@"Server=localhost\SQLEXPRESS;Database={name};Integrated Security=True;Encrypt=True;TrustServerCertificate=True";
await using var db = new ShopDbContext(new DbContextOptionsBuilder<ShopDbContext>()
    .UseSqlServer(connection).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);
var adminPassword = Password();
var start = new ProcessStartInfo("dotnet", "bin/Debug/net10.0/SetupZone.dll")
{
    WorkingDirectory = Path.GetFullPath("src/SetupZone"), UseShellExecute = false,
    RedirectStandardOutput = true, CreateNoWindow = true
};
start.Environment["DOTNET_ENVIRONMENT"] = "Development";
start.Environment["ASPNETCORE_URLS"] = "https://127.0.0.1:0";
start.Environment["ConnectionStrings__ShopDb"] = connection;
start.Environment["DevelopmentAdmin__Email"] = "admin@example.test";
start.Environment["DevelopmentAdmin__Password"] = adminPassword;
start.Environment["AI__SimulateFailure"] = "true";
start.Environment["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information";

using var server = new Process { StartInfo = start };
var ready = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
server.OutputDataReceived += (_, line) =>
{
    var match = Regex.Match(line.Data ?? "", @"Now listening on: https://127\.0\.0\.1:(\d+)");
    if (match.Success) ready.TrySetResult(new Uri($"https://localhost:{match.Groups[1].Value}"));
};
var creator = db.GetService<IRelationalDatabaseCreator>();
var started = false;
await creator.CreateAsync(); // Fails if this database already exists.
try
{
    await db.Database.MigrateAsync();
    started = server.Start();
    server.BeginOutputReadLine();
    var origin = await ready.Task.WaitAsync(TimeSpan.FromSeconds(40));
    HttpClient Browser() => new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }) { BaseAddress = origin };
    using var customer = Browser();
    using var admin = Browser();
    var password = Password();
    var register = await customer.GetStringAsync("/Account/Register");
    var login = await customer.GetStringAsync("/Account/Login");
    Check(!HasMailUi(register + login), "No confirmation or recovery links");
    foreach (var action in new[] { "Verify", "Resend", "ForgotPassword", "ResetPassword" })
    {
        var path = "/Account/" + action;
        Check((await customer.GetAsync(path)).StatusCode == HttpStatusCode.NotFound &&
            (await Post(customer, path, login, new())).StatusCode == HttpStatusCode.NotFound, $"{path} GET and POST removed");
    }

    Task<HttpResponseMessage> Register(string email, string secret) => Post(customer, "/Account/Register", register, new()
    {
        ["Email"] = email, ["Password"] = secret, ["ConfirmPassword"] = secret,
        ["ReturnUrl"] = "/Orders", ["Role"] = ShopRoles.Administrator,
        ["FirstName"] = "Maya", ["LastName"] = "Levin", ["PhoneNumber"] = "050-1234567"
    });
    Check(await Shows(await Register("bad@.domain", password), "Enter an email address"), "Invalid format rejected");
    Check((await Register("ab@az", Guid.NewGuid().ToString("N"))).StatusCode == HttpStatusCode.OK &&
        !await db.Users.AnyAsync(u => u.Email == "ab@az") && Redirect(await customer.GetAsync("/Profile"), "/Account/Login"),
        "Weak password creates neither an account nor a session");
    var created = await Register("ab@az", password);
    Check(created.StatusCode == HttpStatusCode.Redirect && created.Headers.Location?.OriginalString == "/",
        "Registration goes directly home even with a return URL");
    Check(created.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(c =>
        c.StartsWith("__Host-SetupZone.Identity.") && c.Contains("secure", StringComparison.OrdinalIgnoreCase) &&
        c.Contains("httponly", StringComparison.OrdinalIgnoreCase) && c.Contains("samesite=lax", StringComparison.OrdinalIgnoreCase) &&
        !c.Contains("expires=", StringComparison.OrdinalIgnoreCase) && !c.Contains("max-age=", StringComparison.OrdinalIgnoreCase)),
        "Registration issues a secure, non-persistent Identity cookie");
    var registered = await db.Users.SingleAsync(u => u.Email == "ab@az");
    var roles = await (from link in db.UserRoles join role in db.Roles on link.RoleId equals role.Id
                       where link.UserId == registered.Id select role.Name).ToListAsync();
    Check(!registered.EmailConfirmed && roles.SequenceEqual([ShopRoles.Customer]),
        "Unverified account receives only Customer despite submitted administrator role");
    var home = await customer.GetStringAsync("/");
    var header = Regex.Match(home, @"<header\b.*?</header>", RegexOptions.Singleline).Value;
    Check(header.Contains("Maya Levin") && header.Contains("My Profile") && header.Contains("href=\"/Profile\"") &&
        header.Contains("My Orders") && header.Contains("href=\"/Orders\"") && header.Contains("Logout") &&
        header.Contains("action=\"/Account/Logout\"") && !header.Contains("/Account/Login") &&
        !header.Contains("/Account/Register") && !header.Contains("Admin Dashboard"),
        "First home page shows the signed-in customer's navigation");
    var profile = await customer.GetStringAsync("/Profile");
    Check(!HasMailUi(profile) && profile.Contains("050-1234567") &&
        (await customer.GetStringAsync("/Orders")).Contains("No orders yet"),
        "Profile and orders available immediately without a login request");
    using var guest = Browser();
    var duplicate = await Post(guest, "/Account/Register", await guest.GetStringAsync("/Account/Register"), new()
    {
        ["Email"] = "AB@AZ", ["Password"] = password, ["ConfirmPassword"] = password,
        ["FirstName"] = "Maya", ["LastName"] = "Levin"
    });
    Check(await Shows(duplicate, "already registered") && await db.Users.CountAsync() == 2 &&
        Redirect(await guest.GetAsync("/Orders"), "/Account/Login"), "Duplicate refused and guest stays signed out");
    var denied = await customer.GetAsync("/Admin");
    Check(Redirect(denied, "/Account/AccessDenied") &&
        (await customer.GetAsync(denied.Headers.Location)).StatusCode == HttpStatusCode.Forbidden, "Customer denied admin access");
    Check(Redirect(await Login(admin, "admin@example.test", adminPassword, "/Admin"), "/Admin") &&
        (await admin.GetStringAsync("/Admin")).Contains("Store overview"), "Admin login and dashboard");

    Dictionary<string,string> Contact() => new()
    {
        ["PhoneNumber"] = "052-1234567", ["DeliveryAddress"] = "14 Olive Street",
        ["City"] = "Haifa", ["PostalCode"] = "3100001"
    };
    var details = Contact();
    details["FirstName"] = "Maya";
    details["LastName"] = "Levin";
    Check(Redirect(await Post(customer, "/Profile", profile, details), "/Profile"), "Profile saved");
    var change = await customer.GetStringAsync("/Profile/ChangeEmail");
    Task<HttpResponseMessage> Change(string email, string current) =>
        Post(customer, "/Profile/ChangeEmail", change, new() { ["CurrentPassword"] = current, ["Email"] = email });
    Check(await Shows(await Change("new@az", Password()), "Could not verify your password"), "Current password required");
    Check(await Shows(await Change("ADMIN@example.test", password), "unused email"), "Duplicate change refused");
    Check(Redirect(await Change("new@az", password), "/Profile") &&
        (await customer.GetStringAsync("/Profile")).Contains("new@az"), "Email changed and session refreshed");
    var updated = Password();
    Check(Redirect(await Post(customer, "/Profile/ChangePassword", await customer.GetStringAsync("/Profile/ChangePassword"),
        new() { ["CurrentPassword"] = password, ["Password"] = updated, ["ConfirmPassword"] = updated }), "/Profile"),
        "Signed-in password change");
    Check(Redirect(await Post(customer, "/Account/Logout", await customer.GetStringAsync("/Profile"), new()), "/"), "Logout");
    Check(await Shows(await Login(customer, "ab@az", updated, "/Profile"), "email or password is incorrect"), "Old login retired");

    // Reproduce a customer who never activated an account on the previous version.
    var owner = await db.Users.SingleAsync(u => u.Email == "new@az");
    Check(!owner.EmailConfirmed && owner.UserName == owner.Email && owner.PhoneNumber == "052-1234567" &&
        owner.City == "Haifa" && owner.DeliveryAddress == "14 Olive Street" && owner.PostalCode == "3100001",
        "Contact details preserved without marking the address verified");
    await db.Users.Where(u => u.Id == owner.Id).ExecuteUpdateAsync(s =>
        s.SetProperty(u => EF.Property<bool>(u, "RequiresEmailConfirmation"), true));
    Check(Redirect(await Login(customer, "new@az", updated, "/Orders"), "/Orders") &&
        (await customer.GetAsync("/Orders")).IsSuccessStatusCode, "Previously pending customer can sign in");

    using var question = new HttpRequestMessage(HttpMethod.Post, "/Assistant/Ask")
    {
        Content = JsonContent.Create(new { question = "Find me a QHD gaming monitor under 1000 ILS." })
    };
    question.Headers.Add("RequestVerificationToken", Input(await customer.GetStringAsync("/Products"), "__RequestVerificationToken"));
    Check((await customer.SendAsync(question)).StatusCode == HttpStatusCode.ServiceUnavailable &&
        (await customer.GetAsync("/Products")).IsSuccessStatusCode, "Simulated AI outage leaves the shop available");

    var product = await db.Products.FirstAsync(p => p.Sku == ProductSeeder.FeaturedSku);
    Task<int> Stock() => db.Products.Where(p => p.Id == product.Id).Select(p => p.StockQuantity).SingleAsync();
    var buyNow = $"/Cart/BuyNow/{product.Id}";
    async Task<Dictionary<string, string>> Payment(HttpClient browser, string path, string outcome)
    {
        var page = await browser.GetStringAsync(path);
        if (page.Contains("Delivery details", StringComparison.OrdinalIgnoreCase) ||
            Contact().Keys.Any(key => page.Contains($"name=\"{key}\"")))
            throw new Exception($"Unexpected delivery section on {path}");
        var fields = new Dictionary<string, string> { ["Outcome"] = outcome };
        foreach (var key in new[] { "CheckoutId", "Review", "__RequestVerificationToken" })
            fields[key] = Input(page, key);
        return fields;
    }
    Task<HttpResponseMessage> Pay(HttpClient browser, Dictionary<string,string> fields) =>
        browser.PostAsync("/Cart/Confirm", new FormUrlEncodedContent(fields));
    bool NoDelivery(Order order) => order.RecipientName == null && order.DeliveryPhone == null &&
        order.DeliveryAddress == null && order.City == null && order.PostalCode == null;
    var payment = await Payment(customer, buyNow, "Success");
    var first = await Pay(customer, payment);
    var order = await db.Orders.SingleAsync();
    Check(Redirect(first, $"/Orders/Success/{order.Id}") && Redirect(await Pay(customer, payment), $"/Orders/Success/{order.Id}") &&
        await db.Orders.CountAsync() == 1 && await Stock() == product.StockQuantity - 1 &&
        NoDelivery(order) && await db.Users.AnyAsync(u => u.Id == owner.Id && u.PhoneNumber == owner.PhoneNumber &&
            u.DeliveryAddress == owner.DeliveryAddress && u.City == owner.City && u.PostalCode == owner.PostalCode),
        "Duplicate confirmation deducts stock once and leaves saved contacts in the profile only");
    // Simulate an older receipt in the isolated test store.
    await db.Orders.Where(o => o.Id == order.Id).ExecuteUpdateAsync(s => s
        .SetProperty(o => o.RecipientName, "Maya Levin").SetProperty(o => o.DeliveryPhone, owner.PhoneNumber)
        .SetProperty(o => o.DeliveryAddress, owner.DeliveryAddress).SetProperty(o => o.City, owner.City)
        .SetProperty(o => o.PostalCode, owner.PostalCode));
    var receipt = await customer.GetStringAsync($"/Orders/Details/{order.Id}");
    Check(Redirect(await Post(customer, $"/Orders/Cancel/{order.Id}", receipt, new()), "/Orders/Details/") &&
        await db.Orders.AnyAsync(o => o.Status == OrderStatus.Cancelled && o.Total == o.RefundedAmount)
        && await Stock() == product.StockQuantity, "Cancellation restores inventory and records refund");
    await Pay(customer, await Payment(customer, buyNow, "Success"));
    var second = await db.Orders.SingleAsync(o => o.Status == OrderStatus.Pending);
    Check((await customer.GetStringAsync($"/Orders/Details/{order.Id}")).Contains("14 Olive Street") &&
        NoDelivery(second), "New checkout preserves the previous receipt's delivery details");
    await Post(admin, $"/AdminOrders/UpdateStatus/{second.Id}", await admin.GetStringAsync($"/AdminOrders/Details/{second.Id}"),
        new() { ["status"] = "Delivered" });
    Check(await db.Orders.AnyAsync(o => o.Id == second.Id && o.Status == OrderStatus.Delivered), "Admin updates order");
    var productPath = $"/Products/Details/{product.Id}";
    await Post(customer, $"/Reviews/Create/{product.Id}", await customer.GetStringAsync(productPath),
        new() { ["Rating"] = "5", ["Comment"] = "The display is clear." });
    Check((await customer.GetStringAsync(productPath)).Contains("The display is clear.") &&
        await db.ProductReviews.AnyAsync(r => r.CustomerId == owner.Id && r.ProductId == product.Id && r.Rating == 5),
        "Delivered purchase can be reviewed");

    using var other = Browser();
    var otherPassword = Password();
    var otherRegistration = await Post(other, "/Account/Register", await other.GetStringAsync("/Account/Register"), new()
    {
        ["Email"] = "sam@example.test", ["FirstName"] = "Sam", ["LastName"] = "Levy",
        ["Password"] = otherPassword, ["ConfirmPassword"] = otherPassword
    });
    Check(otherRegistration.StatusCode == HttpStatusCode.Redirect && otherRegistration.Headers.Location?.OriginalString == "/" &&
        (await other.GetAsync($"/Orders/Details/{second.Id}")).StatusCode == HttpStatusCode.NotFound,
        "Another customer cannot read the order");
    var emptyProfile = await other.GetStringAsync("/Profile");
    Check(Redirect(await Post(other, "/Profile", emptyProfile, new() { ["FirstName"] = "Sam", ["LastName"] = "Levy" }), "/Profile") &&
        await db.Users.AnyAsync(u => u.Email == "sam@example.test" && u.PhoneNumber == null &&
            u.DeliveryAddress == null && u.City == null && u.PostalCode == null), "Profile accepts no contact details");
    await Post(other, $"/Cart/Add/{product.Id}", await other.GetStringAsync(productPath), new() { ["quantity"] = "2" });
    var invalid = await Payment(other, buyNow, "Invalid");
    Check((await Pay(other, invalid)).StatusCode == HttpStatusCode.BadRequest, "Invalid simulation rejected");
    var stale = await Payment(other, buyNow, "Success");
    var now = DateTimeOffset.UtcNow;
    await db.Products.Where(p => p.Id == product.Id).ExecuteUpdateAsync(s => s
        .SetProperty(p => p.DiscountPercent, 10m).SetProperty(p => p.DiscountStart, now.AddMinutes(-1))
        .SetProperty(p => p.DiscountEnd, now.AddHours(1)));
    Check(await Shows(await Pay(other, stale), "A price or discount changed") &&
        await Stock() == product.StockQuantity - 1 && await db.Orders.CountAsync() == 2,
        "Changed discount requires review and rolls back stock");
    foreach (var path in new[] { buyNow, "/Cart/Checkout" })
    {
        var direct = path == buyNow;
        var quantity = direct ? 1 : 2;
        var before = await Stock();
        var count = await db.Orders.CountAsync();
        Check(Redirect(await Pay(other, await Payment(other, path, "Failure")), "/Cart/Failure") &&
            await db.Orders.CountAsync() == count && await Stock() == before &&
            await db.CartItems.AnyAsync(i => i.ProductId == product.Id && i.Quantity == 2),
            $"{path} decline without delivery preserves orders, stock and cart");
        var approved = await Payment(other, path, "Success");
        var result = await Pay(other, approved);
        var checkoutId = Guid.Parse(approved["CheckoutId"]);
        var paid = await db.Orders.SingleAsync(o => o.CheckoutId == checkoutId);
        Check(Redirect(result, $"/Orders/Success/{paid.Id}") && paid.PaymentSucceeded && paid.IsBuyNow == direct &&
            NoDelivery(paid) && paid.Subtotal == product.Price * quantity && paid.Total == product.Price * .9m * quantity &&
            await Stock() == before - quantity && await db.CartItems.SumAsync(i => i.Quantity) == (direct ? 2 : 0),
            $"{path} approval without delivery applies discount and updates stock and cart");
    }

    await db.Products.Where(p => p.Id == product.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, 1));
    var lastUnit = await Payment(customer, buyNow, "Success");
    var otherPayment = await Payment(other, buyNow, "Success");
    var responses = await Task.WhenAll(Pay(customer, lastUnit), Pay(other, otherPayment));
    Check(responses.Count(r => Redirect(r, "/Orders/Success/")) == 1 && responses.Count(r => Redirect(r, "/Products")) == 1 &&
        await Stock() == 0 && await db.Orders.CountAsync() == 5, "Only one customer gets the last unit");
}
finally
{
    if (started && !server.HasExited)
    {
        server.Kill();
        await server.WaitForExitAsync();
    }
    await creator.DeleteAsync();
}

static string Password() => $"Az!9{Guid.NewGuid():N}";
static bool HasMailUi(string page) =>
    Regex.IsMatch(page, "Resend|ForgotPassword|ResetPassword|email-state|Verify your email|Email verified", RegexOptions.IgnoreCase);
static string Input(string page, string key)
{
    var value = Regex.Match(page, $@"name=""{key}""[^>]*value=""([^""]+)""").Groups[1].Value;
    return value.Length > 0 ? WebUtility.HtmlDecode(value) : throw new Exception($"Missing input {key}");
}
static Task<HttpResponseMessage> Post(HttpClient browser, string path, string page, Dictionary<string,string> fields)
{
    fields["__RequestVerificationToken"] = Input(page, "__RequestVerificationToken");
    return browser.PostAsync(path, new FormUrlEncodedContent(fields));
}
static async Task<HttpResponseMessage> Login(HttpClient browser, string email, string password, string target) =>
    await Post(browser, "/Account/Login", await browser.GetStringAsync("/Account/Login"),
        new() { ["Email"] = email, ["Password"] = password, ["ReturnUrl"] = target });
static bool Redirect(HttpResponseMessage response, string path) =>
    response.StatusCode == HttpStatusCode.Redirect &&
    new Uri(response.RequestMessage!.RequestUri!, response.Headers.Location!).AbsolutePath.StartsWith(path, StringComparison.Ordinal);
static async Task<bool> Shows(HttpResponseMessage response, string message) =>
    response.StatusCode == HttpStatusCode.OK && (await response.Content.ReadAsStringAsync()).Contains(message);
static void Check(bool success, string description)
{
    if (!success) throw new Exception($"FAIL {description}");
    Console.WriteLine($"PASS {description}");
}
