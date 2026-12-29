using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SetupZone.Models;
using SetupZone.ViewModels;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Customer), RequireHttps]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ProfileController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        var form = new ProfileForm
        {
            FirstName = user.FirstName, LastName = user.LastName,
            Email = user.Email
        };
        form.LoadContact(user);
        return View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Index([FromForm] ProfileForm form)
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        form.Email = user.Email;
        if (!ModelState.IsValid) return View(form);
        user.FirstName = form.FirstName.Trim();
        user.LastName = form.LastName.Trim();
        if (user.PhoneNumber != form.PhoneNumber?.Trim()) user.PhoneNumberConfirmed = false;
        user.PhoneNumber = form.PhoneNumber?.Trim();
        user.DeliveryAddress = form.DeliveryAddress?.Trim();
        user.City = form.City?.Trim();
        user.PostalCode = form.PostalCode;
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", "Could not save your profile. Refresh and try again.");
            return View(form);
        }
        TempData["ShopSuccess"] = "Profile saved. Existing orders keep their original delivery details.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordForm());

    [HttpPost]
    public async Task<IActionResult> ChangePassword([FromForm] ChangePasswordForm form)
    {
        if (!ModelState.IsValid) return View(form);
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        var result = await users.ChangePasswordAsync(user, form.CurrentPassword, form.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(form);
        }
        await signIn.RefreshSignInAsync(user);
        TempData["ShopSuccess"] = "Password updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult ChangeEmail() => View(new ChangeEmailForm());

    [HttpPost, EnableRateLimiting("account")]
    public async Task<IActionResult> ChangeEmail([FromForm] ChangeEmailForm form)
    {
        if (!ModelState.IsValid) return View(form);
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        if (!(await signIn.CheckPasswordSignInAsync(user, form.CurrentPassword, true)).Succeeded)
        {
            ModelState.AddModelError("", "Could not verify your password. Check it or try again later.");
            return View(form);
        }

        const string taken = "Choose a different, unused email address.";
        if (users.NormalizeEmail(form.Email) == user.NormalizedEmail)
        {
            ModelState.AddModelError(nameof(form.Email), taken);
            return View(form);
        }

        // SetEmailAsync validates and saves both sign-in fields in one Identity update.
        user.UserName = form.Email;
        try
        {
            var result = await users.SetEmailAsync(user, form.Email);
            if (!result.Succeeded)
            {
                var duplicate = result.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName");
                ModelState.AddModelError(nameof(form.Email), duplicate ? taken : "Could not change your email. Refresh and try again.");
                return View(form);
            }
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(form.Email), taken);
            return View(form);
        }
        await signIn.RefreshSignInAsync(user);
        TempData["ShopSuccess"] = "Email updated. Use your new email next time you sign in.";
        return RedirectToAction(nameof(Index));
    }
}
