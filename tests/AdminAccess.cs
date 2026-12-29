#:property PublishAot=false
#:project ../src/SetupZone/SetupZone.csproj
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using SetupZone.Models;

// One normal login against the local development store. Do not print headers, form values or HTML.
try
{
    var settings = new ConfigurationBuilder().AddUserSecrets<ApplicationUser>().AddEnvironmentVariables().Build();
    if (string.IsNullOrWhiteSpace(settings["DevelopmentAdmin:Email"]) ||
        string.IsNullOrEmpty(settings["DevelopmentAdmin:Password"]))
        throw new InvalidOperationException();

    using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false };
    using var http = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:7000") };
    using var guest = await http.GetAsync("/Admin");
    if (guest.StatusCode != HttpStatusCode.Redirect || guest.Headers.Location?.AbsolutePath != "/Account/Login")
        throw new InvalidOperationException();
    Console.WriteLine("PASS Guest redirected to login");
    var login = await http.GetStringAsync("/Account/Login?ReturnUrl=%2FAdmin");
    if (!login.Contains("SetupZone")) throw new InvalidOperationException();
    var csrf = Regex.Match(login, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""").Groups[1].Value;
    if (csrf.Length == 0) throw new InvalidOperationException();

    using var result = await http.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
    {
        ["__RequestVerificationToken"] = WebUtility.HtmlDecode(csrf),
        ["ReturnUrl"] = "/Admin",
        ["Email"] = settings["DevelopmentAdmin:Email"]!.Trim(),
        ["Password"] = settings["DevelopmentAdmin:Password"]!
    }));
    if (result.StatusCode != HttpStatusCode.Redirect || result.Headers.Location?.OriginalString != "/Admin")
    {
        var page = await result.Content.ReadAsStringAsync();
        Console.WriteLine(page.Contains("Too many unsuccessful") ? "FAIL Account locked" :
            page.Contains("email or password is incorrect") ? "FAIL Configured login rejected" :
            $"FAIL Unexpected login response HTTP {(int)result.StatusCode}");
        return 1;
    }
    Console.WriteLine("PASS Administrator login HTTP 302");
    using var dashboard = await http.GetAsync("/Admin");
    if (dashboard.StatusCode != HttpStatusCode.OK ||
        !(await dashboard.Content.ReadAsStringAsync()).Contains("Store overview"))
        throw new InvalidOperationException();
    Console.WriteLine("PASS Authenticated admin dashboard HTTP 200");
    return 0;
}
catch (Exception error)
{
    Console.WriteLine($"Could not finish the local login check ({error.GetType().Name}).");
    return 1;
}
