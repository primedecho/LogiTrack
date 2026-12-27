using LogiTrack.Api.Configuration;
using LogiTrack.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace LogiTrack.Api.Data;

/// <summary>
/// Ensures application roles exist and provisions a local Manager from secure configuration.
/// </summary>
public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        RoleManager<IdentityRole> roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        UserManager<ApplicationUser> userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        ManagerOptions managerOptions = services.GetRequiredService<IOptions<ManagerOptions>>().Value;
        ILogger logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        await EnsureRoleAsync(roleManager, AppRoles.User);
        await EnsureRoleAsync(roleManager, AppRoles.Manager);
        await AssignUserRoleToUnassignedAccountsAsync(userManager, logger);
        await ProvisionManagerAsync(userManager, managerOptions, logger);
    }

    private static async Task EnsureRoleAsync(RoleManager<IdentityRole> roleManager, string roleName)
    {
        if (await roleManager.RoleExistsAsync(roleName))
        {
            return;
        }

        IdentityResult result = await roleManager.CreateAsync(new IdentityRole(roleName));
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"The {roleName} role could not be created.");
        }
    }

    private static async Task AssignUserRoleToUnassignedAccountsAsync(
        UserManager<ApplicationUser> userManager,
        ILogger logger)
    {
        foreach (ApplicationUser user in userManager.Users.ToList())
        {
            IList<string> roles = await userManager.GetRolesAsync(user);
            if (roles.Count > 0)
            {
                continue;
            }

            IdentityResult result = await userManager.AddToRoleAsync(user, AppRoles.User);
            if (result.Succeeded)
            {
                logger.LogInformation("Assigned the User role to an existing account.");
            }
        }
    }

    private static async Task ProvisionManagerAsync(
        UserManager<ApplicationUser> userManager,
        ManagerOptions options,
        ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(options.Username)
            || string.IsNullOrWhiteSpace(options.Email)
            || string.IsNullOrWhiteSpace(options.Password))
        {
            logger.LogInformation("Manager provisioning is not configured.");
            return;
        }

        ApplicationUser? manager = await userManager.FindByNameAsync(options.Username)
            ?? await userManager.FindByEmailAsync(options.Email);

        if (manager is null)
        {
            manager = new ApplicationUser
            {
                UserName = options.Username.Trim(),
                Email = options.Email.Trim()
            };

            IdentityResult createResult = await userManager.CreateAsync(manager, options.Password);
            if (!createResult.Succeeded)
            {
                logger.LogError("Manager account provisioning failed.");
                return;
            }
        }

        if (!await userManager.IsInRoleAsync(manager, AppRoles.Manager))
        {
            IdentityResult roleResult = await userManager.AddToRoleAsync(manager, AppRoles.Manager);
            if (!roleResult.Succeeded)
            {
                logger.LogError("The Manager role could not be assigned.");
                return;
            }
        }

        logger.LogInformation("Manager account is provisioned.");
    }
}
