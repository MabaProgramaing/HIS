using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Orders;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>
/// One version of a clinical order as pharmacy saw it (spec §15; HIS-082). The chain answers the
/// question an overwrite destroys: what did this order say when those doses went out?
/// </summary>
public sealed record PharmacyOrderVersionDto(
    Guid Id,
    int OrderVersion,
    bool IsCurrentVersion,
    PharmacyOrderStatus Status,
    string MedicationDisplay,
    string? DoseDisplay,
    MedicationRoute Route,
    string? FrequencyDisplay,
    DateOnly StartDate,
    DateOnly? EndDate,
    decimal DispensedQuantity,
    int DispenseCount,
    DateTimeOffset ReceivedAt,
    DateTimeOffset StatusChangedAt,
    string? AmendmentReason,
    Guid? SupersedesPharmacyOrderId,
    bool IsVerified,
    PharmacyOrderAmendmentDto? Amendment);

// ---- Query -----------------------------------------------------------------------------------

/// <summary>
/// The whole version chain of one clinical order, oldest first. Takes any version's id -- a
/// pharmacist arriving from a dispense record holds the superseded one, not the live one.
/// </summary>
public sealed record GetPharmacyOrderVersionsQuery(Guid PharmacyOrderId)
    : IQuery<Result<IReadOnlyList<PharmacyOrderVersionDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:orders:read";
}

public sealed class GetPharmacyOrderVersionsQueryValidator : AbstractValidator<GetPharmacyOrderVersionsQuery>
{
    public GetPharmacyOrderVersionsQueryValidator() => RuleFor(x => x.PharmacyOrderId).NotEmpty();
}

public sealed class GetPharmacyOrderVersionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPharmacyOrderVersionsQuery, Result<IReadOnlyList<PharmacyOrderVersionDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyOrderVersionDto>>> Handle(
        GetPharmacyOrderVersionsQuery request, CancellationToken cancellationToken)
    {
        var medicationOrderId = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.Id == request.PharmacyOrderId)
            .Select(o => (Guid?)o.MedicationOrderId)
            .FirstOrDefaultAsync(cancellationToken);

        if (medicationOrderId is not { } clinicalOrderId)
            return Result.Failure<IReadOnlyList<PharmacyOrderVersionDto>>(
                Error.NotFound("PharmacyOrder.NotFound", "This pharmacy order does not exist."));

        var rows = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.MedicationOrderId == clinicalOrderId)
            .Select(o => new
            {
                Order = o,
                DispenseCount = dbContext.Dispenses.Count(
                    d => d.PharmacyOrderId == o.Id
                         && (d.Status == DispenseStatus.Finalized || d.Status == DispenseStatus.PartiallyFinalized)),
                IsVerified = dbContext.PharmacyVerifications.Any(
                    v => v.PharmacyOrderId == o.Id
                         && v.OrderVersion == o.OrderVersion
                         && (v.Outcome == VerificationOutcome.Verified || v.Outcome == VerificationOutcome.VerifiedWithIntervention)),
            })
            .ToListAsync(cancellationToken);

        var byId = rows.ToDictionary(r => r.Order.Id, r => r.Order);

        var versions = rows
            .OrderBy(r => r.Order.OrderVersion)
            .Select(r =>
            {
                var order = r.Order;
                var previous = order.SupersedesPharmacyOrderId is { } previousId
                    ? byId.GetValueOrDefault(previousId)
                    : null;

                return new PharmacyOrderVersionDto(
                    order.Id,
                    order.OrderVersion,
                    order.IsCurrentVersion,
                    order.Status,
                    order.MedicationDisplay,
                    order.DoseDisplay,
                    order.Route,
                    order.FrequencyDisplay,
                    order.StartDate,
                    order.EndDate,
                    order.DispensedQuantity,
                    r.DispenseCount,
                    order.ReceivedAt,
                    order.StatusChangedAt,
                    order.AmendmentReason,
                    order.SupersedesPharmacyOrderId,
                    r.IsVerified,
                    previous is null ? null : PharmacyOrderAmendments.Between(previous, order));
            })
            .ToList();

        return Result.Success<IReadOnlyList<PharmacyOrderVersionDto>>(versions);
    }
}

/// <summary>
/// The one place that says what changed between two versions, so the card, the history and any
/// future report cannot disagree about whether the dose moved.
/// </summary>
public static class PharmacyOrderAmendments
{
    public static PharmacyOrderAmendmentDto Between(PharmacyOrder previous, PharmacyOrder current) =>
        new(
            previous.Id,
            previous.OrderVersion,
            previous.MedicationConceptId != current.MedicationConceptId
            || !string.Equals(previous.MedicationDisplay, current.MedicationDisplay, StringComparison.Ordinal),
            previous.DoseValue != current.DoseValue
            || !string.Equals(previous.DoseDisplay, current.DoseDisplay, StringComparison.Ordinal),
            previous.Route != current.Route,
            !string.Equals(previous.FrequencyDisplay, current.FrequencyDisplay, StringComparison.Ordinal),
            previous.StartDate != current.StartDate || previous.EndDate != current.EndDate,
            previous.MedicationDisplay,
            previous.DoseDisplay,
            previous.Route,
            previous.FrequencyDisplay,
            previous.StartDate,
            previous.EndDate,
            previous.DispensedQuantity,
            current.AmendmentReason);
}
