using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Routing;

// ---- Routing rules, and a way to try one before it goes live (spec §4; HIS-091) -----------------

public sealed record RoutingRuleDto(
    Guid Id,
    Guid? FacilityId,
    int Sequence,
    string Name,
    EncounterType? EncounterType,
    OrderPriority? Priority,
    RoutedMedicationClass MedicationClass,
    Guid? WardId,
    string? WardName,
    Guid TargetPharmacyLocationId,
    string? TargetPharmacyLocationName,
    bool RequiresTargetOpen,
    bool IsActive,
    string? Notes);
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]

public sealed record RoutingRulesQuery(Guid? FacilityId = null, bool ActiveOnly = true)
    : IQuery<Result<IReadOnlyList<RoutingRuleDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:routing:read";
}

public sealed class RoutingRulesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<RoutingRulesQuery, Result<IReadOnlyList<RoutingRuleDto>>>
{
    public async Task<Result<IReadOnlyList<RoutingRuleDto>>> Handle(
        RoutingRulesQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.RoutingRules.AsNoTracking()
            .Where(r => !request.ActiveOnly || r.IsActive)
            .Where(r => request.FacilityId == null || r.FacilityId == null || r.FacilityId == request.FacilityId)
            .Select(r => new RoutingRuleDto(
                r.Id,
                r.FacilityId,
                r.Sequence,
                r.Name,
                r.EncounterType,
                r.Priority,
                r.MedicationClass,
                r.WardId,
                dbContext.Wards.Where(w => w.Id == r.WardId).Select(w => w.NameEn).FirstOrDefault(),
                r.TargetPharmacyLocationId,
                dbContext.PharmacyLocations.Where(l => l.Id == r.TargetPharmacyLocationId).Select(l => l.NameEn).FirstOrDefault(),
                r.RequiresTargetOpen,
                r.IsActive,
                r.Notes))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<RoutingRuleDto>>(rows.OrderBy(r => r.Sequence).ToList());
    }
}
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record SaveRoutingRuleCommand(
    int Sequence,
    string Name,
    Guid TargetPharmacyLocationId,
    Guid? Id = null,
    Guid? FacilityId = null,
    EncounterType? EncounterType = null,
    OrderPriority? Priority = null,
    RoutedMedicationClass MedicationClass = RoutedMedicationClass.Any,
    Guid? WardId = null,
    bool RequiresTargetOpen = true,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:routing:govern";

    public string EntityName => "RoutingRule";

    public string? EntityId => Id?.ToString();

    public string? Summary => $"Routing rule {Sequence} '{Name}' → location {TargetPharmacyLocationId}";
}

public sealed class SaveRoutingRuleCommandValidator : AbstractValidator<SaveRoutingRuleCommand>
{
    public SaveRoutingRuleCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TargetPharmacyLocationId).NotEmpty();
        RuleFor(x => x.Sequence).InclusiveBetween(0, 9999);
        RuleFor(x => x.MedicationClass).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class SaveRoutingRuleCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveRoutingRuleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveRoutingRuleCommand request, CancellationToken cancellationToken)
    {
        var target = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == request.TargetPharmacyLocationId && l.IsActive)
            .Select(l => new { l.AllowsControlledDrugs, l.AllowsHazardous, l.AllowsCompounding })
            .FirstOrDefaultAsync(cancellationToken);

        if (target is null)
        {
            return Result.Failure<Guid>(Error.Validation(
                "RoutingRule.InvalidTarget", "A rule must route to an active pharmacy location."));
        }

        // The engine skips a rule whose target cannot hold the class (a location's flags can change
        // after the rule was written), but a rule saved that way is dead on arrival: it never routes
        // anything and nobody is told. Refuse it while the person writing it is still looking.
        var targetHoldsClass = request.MedicationClass switch
        {
            RoutedMedicationClass.Controlled => target.AllowsControlledDrugs,
            RoutedMedicationClass.Hazardous => target.AllowsHazardous,
            RoutedMedicationClass.Compounded => target.AllowsCompounding,
            _ => true,
        };

        if (!targetHoldsClass)
        {
            return Result.Failure<Guid>(Error.Validation(
                "RoutingRule.TargetCannotHoldClass",
                $"The selected location is not authorised for {request.MedicationClass} medicines, so this rule would never route anything."));
        }

        try
        {
            if (request.Id is { } id)
            {
                var existing = await dbContext.RoutingRules.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

                if (existing is null)
                    return Result.Failure<Guid>(Error.NotFound("RoutingRule.NotFound", "The rule does not exist."));

                existing.Update(
                    request.Sequence, request.Name, request.TargetPharmacyLocationId, request.EncounterType,
                    request.Priority, request.MedicationClass, request.WardId, request.RequiresTargetOpen, request.Notes);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(existing.Id);
            }

            var created = RoutingRule.Create(
                request.Sequence, request.Name, request.TargetPharmacyLocationId, request.FacilityId,
                request.EncounterType, request.Priority, request.MedicationClass, request.WardId,
                request.RequiresTargetOpen, request.Notes);

            await unitOfWork.Repository<RoutingRule>().AddAsync(created, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(created.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("RoutingRule.Invalid", ex.Message));
        }
    }
}

public sealed record DeactivateRoutingRuleCommand(Guid Id)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:routing:govern";

    public string EntityName => "RoutingRule";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Routing rule {Id} deactivated";
}

public sealed class DeactivateRoutingRuleCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<DeactivateRoutingRuleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(DeactivateRoutingRuleCommand request, CancellationToken cancellationToken)
    {
        var rule = await dbContext.RoutingRules.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (rule is null)
            return Result.Failure<Guid>(Error.NotFound("RoutingRule.NotFound", "The rule does not exist."));

        rule.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(rule.Id);
    }
}

/// <summary>
/// Tries the rules against a hypothetical order without touching anything (spec §4; HIS-091).
///
/// The screen calls this "test an order", and it is the difference between a rules editor somebody
/// trusts and one they are afraid of: a person who can see that rule 20 would have sent this to the
/// theatre satellite will write rule 20. One who has to find out by dispensing will not.
/// </summary>
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]
public sealed record TestRoutingQuery(
    EncounterType? EncounterType = null,
    OrderPriority Priority = OrderPriority.Routine,
    Guid? MedicationConceptId = null,
    Guid? WardId = null,
    Guid? FacilityId = null,
    DateTimeOffset? At = null) : IQuery<Result<RoutingOutcome>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:routing:read";
}

public sealed class TestRoutingQueryHandler(
    IApplicationDbContext dbContext, IPharmacyRoutingService routing, IDateTimeProvider clock)
    : IRequestHandler<TestRoutingQuery, Result<RoutingOutcome>>
{
    public async Task<Result<RoutingOutcome>> Handle(TestRoutingQuery request, CancellationToken cancellationToken)
    {
        var classes = await PharmacyRoutingService.ClassesOfAsync(dbContext, request.MedicationConceptId, cancellationToken);

        var outcome = await routing.RouteAsync(
            new RoutingRequest(request.EncounterType, request.Priority, classes, request.WardId, request.FacilityId),
            request.At ?? clock.UtcNow,
            cancellationToken);

        return Result.Success(outcome);
    }
}

/// <summary>Sends an order through the rules again — after the rules changed, or after a manual assignment.</summary>
public sealed record RerouteOrderCommand(Guid PharmacyOrderId)
    : ICommand<Result<RoutingOutcome>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:orders:manage";

    public string EntityName => "PharmacyOrder";

    public string? EntityId => PharmacyOrderId.ToString();

    public string? Summary => $"Pharmacy order {PharmacyOrderId} re-routed";
}

public sealed class RerouteOrderCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IPharmacyRoutingService routing, IDateTimeProvider clock)
    : IRequestHandler<RerouteOrderCommand, Result<RoutingOutcome>>
{
    public async Task<Result<RoutingOutcome>> Handle(RerouteOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.PharmacyOrders.FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<RoutingOutcome>(Error.NotFound("PharmacyOrder.NotFound", "The order does not exist."));

        // Where a dispensed, cancelled or superseded order was handled is history; moving it now would
        // rewrite that record and put a finished order back on another location's work list.
        if (order.IsClosed)
            return Result.Failure<RoutingOutcome>(Error.Conflict(
                "PharmacyOrder.Closed", "This order is closed; where it was handled can no longer change."));

        var outcome = await routing.RouteOrderAsync(order, clock.UtcNow, cancellationToken);

        if (outcome.PharmacyLocationId is { } locationId)
        {
            order.RouteToLocation(locationId, outcome.RoutingRuleId, outcome.Reason, clock.UtcNow);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(outcome);
    }
}
