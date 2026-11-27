
using Microsoft.AspNetCore.Identity;

namespace AcxiomCRM.Data
{
    public static class IdentitySeeder
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            var roleManager = services
                .GetRequiredService<RoleManager<IdentityRole>>();

            var userManager = services
                .GetRequiredService<UserManager<IdentityUser>>();

            var configuration = services
                .GetRequiredService<IConfiguration>();

            string[] roles =
            {
                "Admin",
                "Manager",
                "SalesExecutive"
            };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    var result = await roleManager.CreateAsync(
                        new IdentityRole(role));

                    if (!result.Succeeded)
                        throw new Exception("Role creation failed.");
                }
            }

            foreach (var role in roles)
            {
                string email =
                    $"{role.ToLowerInvariant()}@acxiomcrm.com";

                var user =
                    await userManager.FindByEmailAsync(email);

                if (user == null)
                {
                    string password =
                        configuration[$"SeedUsers:{role}:Password"]
                        ?? throw new Exception(
                            $"Missing password for {role}");

                    user = new IdentityUser
                    {
                        UserName = email,
                        Email = email,
                        EmailConfirmed = true,
                        LockoutEnabled = true
                    };

                    var result =
                        await userManager.CreateAsync(user, password);

                    if (!result.Succeeded)
                    {
                        throw new Exception(string.Join(", ",
                            result.Errors.Select(e => e.Description)));
                    }

                    var roleResult =
                        await userManager.AddToRoleAsync(user, role);

                    if (!roleResult.Succeeded)
                        throw new Exception("Role assignment failed.");
                }
                else
                {
                    var existingRoles =
                        await userManager.GetRolesAsync(user);

                    if (role == "Admin")
                    {
                        if (existingRoles.Count != 1 ||
                            !existingRoles.Contains("Admin"))
                        {
                            throw new Exception(
                                "Administrator account has an invalid role.");
                        }
                    }
                    else
                    {
                        if (existingRoles.Count != 1 ||
                            (!existingRoles.Contains("Manager") &&
                             !existingRoles.Contains("SalesExecutive")))
                        {
                            throw new Exception(
                                $"Existing account has an invalid role: {email}");
                        }
                    }
                }
            }
        }
    }
}
