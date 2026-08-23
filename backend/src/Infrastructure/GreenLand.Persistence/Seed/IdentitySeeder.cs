using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Idempotent, runs on every startup in every environment (not just Development) so the fixed
/// module-permission catalog and the Administrator role always exist before anyone can log in.
/// </summary>
public static class IdentitySeeder
{
    private static readonly (string Code, string Description)[] ModulePermissions =
    [
        ("module:shell", "Open the GreenLand HIS application launcher."),
        ("module:emr", "Open the Electronic Medical Records module."),
        ("module:billing", "Open the Billing module."),
        ("module:hr", "Open the HR module."),
        ("module:inventory", "Open the Inventory module."),
        ("module:lab", "Open the Lab module."),
        ("module:pharmacy", "Open the Pharmacy module.")
    ];

    private const string AdministratorRoleName = "Administrator";

    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var existingCodes = await dbContext.Permissions.Select(p => p.Code).ToListAsync(cancellationToken);

        var missingPermissions = ModulePermissions
            .Where(mp => !existingCodes.Contains(mp.Code))
            .Select(mp => Permission.Create(mp.Code, mp.Description))
            .ToList();

        if (missingPermissions.Count > 0)
        {
            dbContext.Permissions.AddRange(missingPermissions);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var administrator = await dbContext.Roles
            .Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Name == AdministratorRoleName, cancellationToken);

        if (administrator is null)
        {
            administrator = Role.Create(AdministratorRoleName, "Full access to every GreenLand HIS module.");
            dbContext.Roles.Add(administrator);
        }

        var allPermissions = await dbContext.Permissions.ToListAsync(cancellationToken);

        foreach (var permission in allPermissions)
            administrator.AddPermission(permission);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
