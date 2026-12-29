using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddAntiforgery(options => options.Cookie.SecurePolicy = CookieSecurePolicy.Always);
var connection = builder.Configuration.GetConnectionString("ShopDb")
    ?? throw new InvalidOperationException("Configure the ShopDb connection string.");
builder.Services.AddDbContext<ShopDbContext>(options => options.UseSqlServer(connection));
var store = new StoreSession(connection, builder.Environment.IsDevelopment());
builder.Services.AddSingleton(store);
builder.Services.Configure<CookieTempDataProviderOptions>(options =>
    options.Cookie.Name = $"SetupZone.TempData.{store.Scope}");

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 8;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
})
.AddEntityFrameworkStores<ShopDbContext>();

// Localhost cookies are shared across ports. Bind both the cookie and its ticket to this store.
builder.Services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
    .Configure<IDataProtectionProvider>((options, protection) =>
    {
        options.TicketDataFormat = new TicketDataFormat(protection.CreateProtector("SetupZone.Identity", store.Scope));
    });
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = $"__Host-SetupZone.Identity.{store.Scope}";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(1);
});
builder.Services.AddScoped<IdentitySeeder>();
builder.Services.AddScoped<PricingService>();
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<CheckoutService>();
builder.Services.AddScoped<CancellationService>();
builder.Services.AddScoped<ProductImageStore>();
builder.Services.AddScoped<ShoppingAssistant>();
builder.Services.AddScoped<ChatSession>();
builder.Services.AddScoped<ChatCart>();
builder.Services.AddHttpClient<RecommendationService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.MaxResponseContentBufferSize = 64 * 1024;
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
.RemoveAllLoggers();

builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("account", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("chat", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1) }));
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        if (!context.HttpContext.Request.Path.StartsWithSegments("/Assistant"))
        {
            await context.HttpContext.Response.WriteAsync("Too many account requests. Please wait a minute before trying again.", token);
            return;
        }
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { message = "Too many questions. Please try again in a minute." }, token);
    };
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var identity = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();
    await identity.SeedRolesAsync();
    if (app.Environment.IsDevelopment())
    {
        await identity.SeedDevelopmentAdminAsync(app.Configuration);
        var db = scope.ServiceProvider.GetRequiredService<ShopDbContext>();
        await ProductSeeder.SeedAsync(db);
    }
}

// Keep exception details and request headers out of browser responses, even during a local demo.
app.UseExceptionHandler(error => error.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    context.Response.ContentType = "text/plain; charset=utf-8";
    await context.Response.WriteAsync("The shop could not complete this request. Please try again.");
}));
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
