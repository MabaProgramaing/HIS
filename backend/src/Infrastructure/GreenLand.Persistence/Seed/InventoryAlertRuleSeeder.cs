using GreenLand.Application.Features.Alerting;
using GreenLand.Application.Features.Pharmacy.Integration;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// A fresh install alerts somebody. Seven inventory events were detected, enveloped and delivered to
/// whoever an <see cref="InventoryAlertRule"/> named -- and nothing could create a rule, so every alert
/// was silent by construction. This gives each alertable event one group-wide rule for its module's
/// default role -- Inventory Controller for inventory, Pharmacy Manager for pharmacy, with Infection
/// Control added for the two stewardship events (HIS-057) -- unless the event has a rule of any kind
/// already (a hospital that switched one off or pointed it elsewhere keeps its decision). Reference
/// data, not demo data: runs in every environment.
/// </summary>
public static class InventoryAlertRuleSeeder
{
    public const string DefaultRecipientRoleName = "Inventory Controller";

    public const string PharmacyRecipientRoleName = "Pharmacy Manager";

    public const string InfectionControlRoleName = "Infection Control";

    /// <summary>The events Infection Control hears about as well as the pharmacy manager (spec §23, §39).</summary>
    private static readonly string[] InfectionControlEvents =
    [
        PharmacyEventTypes.RestrictedAntimicrobialRequested,
        PharmacyEventTypes.RecallFollowUpCreated,
    ];

    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var roles = await dbContext.Roles
            .Where(r => r.Name == DefaultRecipientRoleName || r.Name == PharmacyRecipientRoleName || r.Name == InfectionControlRoleName)
            .Select(r => new { r.Name, r.Id })
            .ToListAsync(cancellationToken);

        var roleByName = roles.ToDictionary(r => r.Name, r => r.Id, StringComparer.Ordinal);

        // Including switched-off and deleted rules: an event somebody has already made a decision about
        // is not "unconfigured", and re-seeding it would undo that decision on the next boot.
        var configured = await dbContext.InventoryAlertRules
            .IgnoreQueryFilters()
            .Select(r => r.EventType)
            .Distinct()
            .ToListAsync(cancellationToken);

        var added = 0;

        foreach (var eventType in AlertCatalog.EventTypes)
        {
            if (configured.Contains(eventType.EventType, StringComparer.OrdinalIgnoreCase))
                continue;

            var module = AlertCatalog.ModuleFor(eventType.EventType) ?? AlertModule.Inventory;
            var defaultRole = module == AlertModule.Pharmacy ? PharmacyRecipientRoleName : DefaultRecipientRoleName;

            if (!roleByName.TryGetValue(defaultRole, out var recipientRoleId))
                continue;

            dbContext.InventoryAlertRules.Add(InventoryAlertRule.Create(eventType.EventType, recipientRoleId));
            added++;

            if (InfectionControlEvents.Contains(eventType.EventType, StringComparer.OrdinalIgnoreCase)
                && roleByName.TryGetValue(InfectionControlRoleName, out var infectionControlRoleId))
            {
                dbContext.InventoryAlertRules.Add(InventoryAlertRule.Create(eventType.EventType, infectionControlRoleId));
                added++;
            }
        }

        if (added > 0)
            await dbContext.SaveChangesAsync(cancellationToken);
    }
}
