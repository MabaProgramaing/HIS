using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Alerting;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Alerting;

// ---- Who hears a pharmacy alert (HIS-057) ----------------------------------------------------------
//
// The pharmacy pages show a "Notify" indicator beside a recall follow-up or a restricted order: which
// roles the alert rules route that event to, and how many people that currently reaches. It reads the
// same rules the handler applies -- the facility override included -- so what the page says and what
// the handler does cannot drift.

public sealed record AlertRecipientRoleDto(Guid RoleId, string RoleName, int ActiveMemberCount);

/// <param name="IsFacilityOverride">True when a site-specific rule applied instead of the group-wide default.</param>
public sealed record AlertRecipientsDto(
    string EventType,
    string Title,
    Guid? FacilityId,
    bool IsFacilityOverride,
    IReadOnlyList<AlertRecipientRoleDto> Roles)
{
    public int ActiveRecipientCount => Roles.Sum(r => r.ActiveMemberCount);
}

/// <summary>Who an alertable pharmacy event reaches, at the facility of a pharmacy location or group-wide.</summary>
public sealed record GetPharmacyAlertRecipientsQuery(string EventType, Guid? PharmacyLocationId = null)
    : IQuery<Result<AlertRecipientsDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:alerts:read";
}

public sealed class GetPharmacyAlertRecipientsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPharmacyAlertRecipientsQuery, Result<AlertRecipientsDto>>
{
    public async Task<Result<AlertRecipientsDto>> Handle(GetPharmacyAlertRecipientsQuery request, CancellationToken cancellationToken)
    {
        var eventType = request.EventType?.Trim() ?? string.Empty;

        if (AlertCatalog.ModuleFor(eventType) != AlertModule.Pharmacy)
            return Result.Failure<AlertRecipientsDto>(Error.Validation("Alert.NotPharmacyEvent", "The event is not an alertable pharmacy event."));

        Guid? facilityId = null;

        if (request.PharmacyLocationId is { } locationId)
        {
            facilityId = await dbContext.PharmacyLocations.AsNoTracking()
                .Where(l => l.Id == locationId)
                .Select(l => dbContext.Warehouses.Where(w => w.Id == l.WarehouseId).Select(w => w.FacilityId).FirstOrDefault())
                .FirstOrDefaultAsync(cancellationToken);
        }

        var rules = await dbContext.InventoryAlertRules.AsNoTracking()
            .Where(r => r.EventType == eventType && r.IsActive && (r.FacilityId == facilityId || r.FacilityId == null))
            .Select(r => new { r.FacilityId, r.RecipientRoleId })
            .ToListAsync(cancellationToken);

        // Same precedence as the handler: a site that said who to tell replaces the group-wide default.
        var overridden = facilityId is not null && rules.Any(r => r.FacilityId == facilityId);
        var applicable = overridden
            ? rules.Where(r => r.FacilityId == facilityId)
            : rules.Where(r => r.FacilityId == null);

        var roleIds = applicable.Select(r => r.RecipientRoleId).Distinct().ToList();

        var roles = await dbContext.Roles.AsNoTracking()
            .Where(r => roleIds.Contains(r.Id))
            .OrderBy(r => r.Name)
            .Select(r => new AlertRecipientRoleDto(
                r.Id, r.Name, dbContext.AppUsers.Count(u => u.IsActive && u.Roles.Any(role => role.Id == r.Id))))
            .ToListAsync(cancellationToken);

        return Result.Success(new AlertRecipientsDto(eventType, AlertCatalog.TitleFor(eventType), facilityId, overridden, roles));
    }
}
