using Microsoft.AspNetCore.Identity;
using SetupZone.Models;

namespace SetupZone.Data;

public class IdentitySeeder(RoleManager<IdentityRole> roles, UserManager<ApplicationUser> users, ShopDbContext db)
{
    public async Task SeedRolesAsync()
    {
        foreach (var name in new[] { ShopRoles.Administrator, ShopRoles.Customer })
        {
            if (!await roles.RoleExistsAsync(name))
            {
                EnsureSuccess(await roles.CreateAsync(new IdentityRole(name)));
            }
        }
    }

    public async Task SeedDevelopmentAdminAsync(IConfiguration configuration)
    {
        var email = configuration["DevelopmentAdmin:Email"]?.Trim();
        var password = configuration["DevelopmentAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            return;
        }

        // Never promote an existing customer or reset an existing password on startup.
        if (await users.FindByEmailAsync(email) is not null)
        {
            return;
        }

        var admin = new ApplicationUser
        {
            FirstName = "SetupZone",
            LastName = "Administrator",
            Email = email,
            UserName = email
        };

        await using var transaction = await db.Database.BeginTransactionAsync();
        EnsureSuccess(await users.CreateAsync(admin, password));
        EnsureSuccess(await users.AddToRoleAsync(admin, ShopRoles.Administrator));
        await transaction.CommitAsync();
    }

    private static void EnsureSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            var codes = string.Join(", ", result.Errors.Select(e => e.Code));
            throw new InvalidOperationException($"Identity setup failed ({codes}). Check role settings and user secrets.");
        }
    }
}
