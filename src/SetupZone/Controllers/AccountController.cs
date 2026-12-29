using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.ViewModels;
using Microsoft.AspNetCore.RateLimiting;

namespace SetupZone.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AccountController(UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn, ShopDbContext db) : Controller
{
    private const string EmailTaken = "This email is already registered. Log in or use another email.";

    [HttpGet]
    public IActionResult Register(string? returnUrl)
    {
        if (signIn.IsSignedIn(User)) return RedirectToAction("Index", "Home");
        return View(new RegisterViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, EnableRateLimiting("account")]
    public async Task<IActionResult> Register([FromForm] RegisterViewModel model)
    {
        if (signIn.IsSignedIn(User)) return RedirectToAction("Index", "Home");
        if (!ModelState.IsValid) return View(model);

        var user = new ApplicationUser
        {
            PhoneNumber = model.PhoneNumber?.Trim(),
            FirstName = model.FirstName.Trim(),
            LastName = model.LastName.Trim(),
            Email = model.Email.Trim(),
            UserName = model.Email.Trim()
        };

        // Commit the account and its server-selected role together.
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var result = await users.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                if (result.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
                {
                    ModelState.AddModelError(nameof(model.Email), EmailTaken);
                }
                else
                {
                    foreach (var error in result.Errors)
                        ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            var assigned = await users.AddToRoleAsync(user, ShopRoles.Customer);
            if (!assigned.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Could not create your customer account. Please try again.");
                return View(model);
            }
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Two registrations may pass the email check at the same time.
            ModelState.AddModelError(nameof(model.Email), EmailTaken);
            return View(model);
        }

        // Issue the session cookie only after the account and Customer role are committed.
        await signIn.SignInAsync(user, isPersistent: false);
        TempData["ShopSuccess"] = "Account created. You’re signed in.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl)
    {
        if (signIn.IsSignedIn(User)) return RedirectToAction("Index", "Home");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Login([FromForm] LoginViewModel model)
    {
        if (signIn.IsSignedIn(User)) return RedirectToAction("Index", "Home");
        if (!ModelState.IsValid) return View(model);

        var result = await signIn.PasswordSignInAsync(model.Email.Trim(), model.Password,
            isPersistent: false, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            return AfterSignIn(model.ReturnUrl);
        }

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "Too many unsuccessful attempts. Please try again in five minutes."
            : "The email or password is incorrect.");
        return View(model);
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [Authorize, HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    private IActionResult AfterSignIn(string? returnUrl)
    {
        if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction("Index", "Home");
    }
}
