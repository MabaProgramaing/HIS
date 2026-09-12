using GreenLand.Application.Features.Inventory.Alerting;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// A fresh install alerts somebody. Seven inventory events were detected, enveloped and delivered to
/// whoever an <see cref="InventoryAlertRule"/> named -- and nothing could create a rule, so every alert
/// was silent by construction. This gives each alertable event one group-wide rule for the
/// Inventory Controller role, the role that already owns stock integrity and the compliance
/// documents, unless the event has a rule of any kind already (a hospital that switched one off or
/// pointed it elsewhere keeps its decision). Reference data, not demo data: runs in every environment.
/// </summary>
public static class InventoryAlertRuleSeeder
{
    public const string DefaultRecipientRoleName = "Inventory Controller";

    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var roleId = await dbContext.Roles
            .Where(r => r.Name == DefaultRecipientRoleName)
            .Select(r => (Guid?)r.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (roleId is not { } recipientRoleId)
            return;

        // Including switched-off and deleted rules: an event somebody has already made a decision about
        // is not "unconfigured", and re-seeding it would undo that decision on the next boot.
        var configured = await dbContext.InventoryAlertRules
            .IgnoreQueryFilters()
            .Select(r => r.EventType)
            .Distinct()
            .ToListAsync(cancellationToken);

        var missing = InventoryAlertCatalog.EventTypes
            .Where(e => !configured.Contains(e.EventType, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (missing.Count == 0)
            return;

        foreach (var eventType in missing)
            dbContext.InventoryAlertRules.Add(InventoryAlertRule.Create(eventType.EventType, recipientRoleId));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
