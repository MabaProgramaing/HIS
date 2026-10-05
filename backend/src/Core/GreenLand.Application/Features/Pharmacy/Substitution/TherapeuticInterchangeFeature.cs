using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Substitution;

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record InterchangeConditionDto(
    Guid Id,
    InterchangeConditionType ConditionType,
    int? NumericValue,
    string Description,
    string? Notes);

public sealed record InterchangeDoseMappingDto(
    Guid Id,
    decimal OrderedDose,
    Guid OrderedDoseUnitItemId,
    string? OrderedDoseUnitName,
    decimal AlternativeDose,
    Guid AlternativeDoseUnitItemId,
    string? AlternativeDoseUnitName,
    string? Notes);

/// <summary>One approved interchange, with the conditions and dose mapping that govern its use.</summary>
public sealed record InterchangeProtocolDto(
    Guid MedicationAlternativeId,
    Guid OrderedConceptId,
    string OrderedConceptName,
    Guid AlternativeConceptId,
    string AlternativeConceptName,
    int Rank,
    bool RequiresPrescriberApproval,
    decimal? DoseConversionFactor,
    string? Notes,
    IReadOnlyList<InterchangeConditionDto> Conditions,
    IReadOnlyList<InterchangeDoseMappingDto> DoseMappings);

/// <summary>
/// What the protocol makes of applying this interchange to this order (spec §40).
///
/// <para>
/// Three separable facts, kept apart because they have different remedies: what the hospital's rule
/// says (HIS-097), whether the protocol's clinical conditions are met, and what dose the alternative
/// becomes. A pharmacist can be blocked by the first, warned by the second, and still need the third.
/// </para>
/// </summary>
public sealed record InterchangeEvaluationDto(
    bool IsApprovedInterchange,
    Guid? MedicationAlternativeId,
    SubstitutionDecision Decision,
    bool IsAcknowledged,
    IReadOnlyList<string> UnmetConditions,
    decimal? OrderedDose,
    Guid? OrderedDoseUnitItemId,
    decimal? MappedDose,
    Guid? MappedDoseUnitItemId,
    Guid? InterchangeDoseMappingId,
    bool MappedFromExplicitPair,
    string? Message)
{
    /// <summary>The ordered dose's unit as a person reads it; filled in by the query, not the gate.</summary>
    public string? OrderedDoseUnitName { get; init; }

    /// <summary>The mapped dose's unit as a person reads it; filled in by the query, not the gate.</summary>
    public string? MappedDoseUnitName { get; init; }

    /// <summary>True when the swap may be made now, without a prescriber's answer and inside protocol.</summary>
    public bool CanApplyWithoutCeremony =>
        IsApprovedInterchange
        && Decision is SubstitutionDecision.Allowed
        && UnmetConditions.Count == 0;
}

// ---- The gate ------------------------------------------------------------------------------------

/// <summary>
/// The interchange protocol layer over HIS-097's substitution rules (spec §40).
///
/// <para>
/// A static gate, following the pattern <see cref="SubstitutionGate"/> already set for the same
/// reason. It <b>calls</b> that gate rather than re-deriving the decision: "most specific wins" is
/// resolved in exactly one place, and a second, differently-ordered resolution would be the worst
/// outcome of this work.
/// </para>
/// </summary>
public static class InterchangeProtocolGate
{
    public static async Task<InterchangeEvaluationDto> EvaluateAsync(
        IApplicationDbContext dbContext,
        Guid pharmacyOrderId,
        Guid alternativeConceptId,
        Guid? facilityId,
        DateOnly on,
        CancellationToken cancellationToken)
    {
        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.Id == pharmacyOrderId)
            .Select(o => new
            {
                o.MedicationConceptId,
                o.DoseValue,
                o.DoseUnitItemId,
                o.PatientId,
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null || order.MedicationConceptId is not { } orderedConceptId)
        {
            return NotApproved("That order has no medication to interchange.");
        }

        var alternative = await dbContext.MedicationAlternatives.AsNoTracking()
            .FirstOrDefaultAsync(
                a => a.IsActive
                     && a.MedicationConceptId == orderedConceptId
                     && a.AlternativeConceptId == alternativeConceptId
                     && a.AlternativeType == MedicationAlternativeType.TherapeuticInterchange,
                cancellationToken);

        if (alternative is null)
        {
            // Not an approved interchange is a different statement from a forbidden one, and the
            // caller needs to be able to tell them apart.
            return NotApproved("No approved therapeutic interchange links these two medications.");
        }

        var decision = await SubstitutionGate.ResolveAsync(
            dbContext, orderedConceptId, alternativeConceptId, MedicationAlternativeType.TherapeuticInterchange,
            alternative.RequiresPrescriberApproval, facilityId, on, cancellationToken);

        var acknowledged = await SubstitutionGate.IsAcknowledgedAsync(
            dbContext, pharmacyOrderId, orderedConceptId, alternativeConceptId, cancellationToken);

        var unmet = await UnmetConditionsAsync(
            dbContext, alternative.Id, orderedConceptId, alternativeConceptId, order.PatientId, on, cancellationToken);

        var (mappedDose, mappedUnit, mappingId, fromPair) = await MapDoseAsync(
            dbContext, alternative, order.DoseValue, order.DoseUnitItemId, cancellationToken);

        return new InterchangeEvaluationDto(
            true,
            alternative.Id,
            decision.Decision,
            acknowledged,
            unmet,
            order.DoseValue,
            order.DoseUnitItemId,
            mappedDose,
            mappedUnit,
            mappingId,
            fromPair,
            null);
    }

    private static InterchangeEvaluationDto NotApproved(string message) =>
        new(false, null, SubstitutionDecision.Forbidden, false, [], null, null, null, null, null, false, message);

    /// <summary>
    /// Which of the protocol's conditions this order fails. An unknown fact does not satisfy a
    /// condition — see <see cref="InterchangeCondition.IsSatisfiedBy"/>.
    /// </summary>
    private static async Task<IReadOnlyList<string>> UnmetConditionsAsync(
        IApplicationDbContext dbContext,
        Guid medicationAlternativeId,
        Guid orderedConceptId,
        Guid alternativeConceptId,
        Guid? patientId,
        DateOnly on,
        CancellationToken cancellationToken)
    {
        var conditions = await dbContext.InterchangeConditions.AsNoTracking()
            .Where(c => c.MedicationAlternativeId == medicationAlternativeId)
            .ToListAsync(cancellationToken);

        if (conditions.Count == 0)
            return [];

        // Nullable because InterchangeCondition's contract is that an unknown fact does not satisfy
        // a condition. In practice a pharmacy order always names a patient and a patient always has a
        // date of birth, so this stays non-null on every path that exists today -- the guarantee is
        // unit-tested on the entity, where it belongs.
        int? ageYears = null;

        if (patientId is { } id)
        {
            var dateOfBirth = await dbContext.Patients.AsNoTracking()
                .Where(p => p.Id == id)
                .Select(p => (DateOnly?)p.DateOfBirth)
                .FirstOrDefaultAsync(cancellationToken);

            if (dateOfBirth is { } born)
            {
                ageYears = on.Year - born.Year;

                if (born > on.AddYears(-ageYears.Value))
                    ageYears--;
            }
        }

        // Asked of the two concepts' default routes rather than of the order's Route, because those
        // are different type systems -- the order carries a MedicationRoute enum and a concept carries
        // a "route" catalog id, with no mapping between them. Comparing the concepts is also the
        // better question: a therapeutic interchange is a concept-level swap, and "does this change
        // the route" is properly about the two medications.
        var routes = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => c.Id == orderedConceptId || c.Id == alternativeConceptId)
            .Select(c => new { c.Id, c.DefaultRouteItemId })
            .ToListAsync(cancellationToken);

        var orderedRoute = routes.FirstOrDefault(r => r.Id == orderedConceptId)?.DefaultRouteItemId;
        var alternativeRoute = routes.FirstOrDefault(r => r.Id == alternativeConceptId)?.DefaultRouteItemId;

        bool? routesMatch = orderedRoute is { } a && alternativeRoute is { } b ? a == b : null;

        return conditions
            .Where(c => !c.IsSatisfiedBy(ageYears, routesMatch))
            .Select(c => c.Describe())
            .ToList();
    }

    /// <summary>
    /// What the ordered dose becomes. An explicit pair beats the relationship's linear factor, the
    /// same way a narrower substitution rule beats a broader one.
    /// </summary>
    private static async Task<(decimal? Dose, Guid? UnitItemId, Guid? MappingId, bool FromPair)> MapDoseAsync(
        IApplicationDbContext dbContext,
        MedicationAlternative alternative,
        decimal? orderedDose,
        Guid? orderedDoseUnitItemId,
        CancellationToken cancellationToken)
    {
        if (orderedDose is not { } dose)
            return (null, null, null, false);

        var mappings = await dbContext.InterchangeDoseMappings.AsNoTracking()
            .Where(m => m.MedicationAlternativeId == alternative.Id)
            .ToListAsync(cancellationToken);

        var exact = mappings.FirstOrDefault(m => m.Matches(dose, orderedDoseUnitItemId));

        if (exact is not null)
            return (exact.AlternativeDose, exact.AlternativeDoseUnitItemId, exact.Id, true);

        if (alternative.DoseConversionFactor is { } factor)
        {
            // The linear fallback keeps the ordered unit: a ratio says how much, not of what, and
            // inventing a unit here would be worse than carrying the one that was written.
            return (decimal.Round(dose * factor, 4), orderedDoseUnitItemId, null, false);
        }

        return (null, null, null, false);
    }
}

// ---- Applying it ---------------------------------------------------------------------------------

public sealed record ApplyTherapeuticInterchangeCommand(
    Guid PharmacyOrderId,
    Guid AlternativeConceptId,
    Guid? ReasonItemId = null,
    string? OutsideProtocolReason = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:substitution:request";

    public string EntityName => "InterchangeApplication";

    public string? EntityId => PharmacyOrderId.ToString();
}

public sealed class ApplyTherapeuticInterchangeCommandValidator : AbstractValidator<ApplyTherapeuticInterchangeCommand>
{
    public ApplyTherapeuticInterchangeCommandValidator()
    {
        RuleFor(x => x.PharmacyOrderId).NotEmpty();
        RuleFor(x => x.AlternativeConceptId).NotEmpty();
        RuleFor(x => x.OutsideProtocolReason).MaximumLength(1000);
    }
}

/// <summary>
/// Applies an approved interchange to an order, at verification (spec §40).
///
/// <para>
/// Three refusals, in order of how final they are. A <b>forbidden</b> rule stops it outright. A rule
/// that <b>requires the prescriber's agreement</b> stops it until there is one — and raises
/// HIS-097's request if nobody has, because the pharmacist should not have to go and find the right
/// screen. An <b>unmet protocol condition</b> does not stop it: a pharmacist may have a reason the
/// protocol's author did not foresee. It requires a written one, and the record says the interchange
/// was made outside protocol.
/// </para>
/// </summary>
public sealed class ApplyTherapeuticInterchangeCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<ApplyTherapeuticInterchangeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        ApplyTherapeuticInterchangeCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.Id == request.PharmacyOrderId)
            .Select(o => new { o.MedicationConceptId, o.PharmacyLocationId })
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("PharmacyOrder.NotFound", "That order no longer exists."));

        if (order.MedicationConceptId is not { } orderedConceptId)
            return Result.Failure<Guid>(Error.Validation("PharmacyOrder.NoMedication", "That order has no medication to interchange."));

        var facilityId = order.PharmacyLocationId is { } locationId
            ? await FacilityOfAsync(dbContext, locationId, cancellationToken)
            : null;
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var evaluation = await InterchangeProtocolGate.EvaluateAsync(
            dbContext, request.PharmacyOrderId, request.AlternativeConceptId, facilityId, today, cancellationToken);

        if (!evaluation.IsApprovedInterchange)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Interchange.NotApproved", evaluation.Message ?? "That is not an approved therapeutic interchange."));
        }

        if (evaluation.Decision is SubstitutionDecision.Forbidden)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Interchange.Forbidden",
                "This hospital does not permit therapeutic interchange for this medication."));
        }

        if (evaluation.Decision is SubstitutionDecision.RequiresAcknowledgement && !evaluation.IsAcknowledged)
        {
            var requested = await EnsureAcknowledgementRequestedAsync(
                dbContext, request, orderedConceptId, userId, clock.UtcNow, cancellationToken);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Failure<Guid>(Error.Conflict(
                "Interchange.AwaitingPrescriber",
                requested
                    ? "This interchange needs the prescriber's agreement. The request has been raised."
                    : "This interchange is waiting on the prescriber's agreement."));
        }

        // An unmet condition is a warning with a price, not a refusal.
        if (evaluation.UnmetConditions.Count > 0 && string.IsNullOrWhiteSpace(request.OutsideProtocolReason))
        {
            return Result.Failure<Guid>(Error.Validation(
                "Interchange.OutsideProtocol",
                $"This interchange falls outside its protocol ({string.Join("; ", evaluation.UnmetConditions)}). "
                + "Applying it anyway requires a reason."));
        }

        var acknowledgementId = await dbContext.SubstitutionAcknowledgements.AsNoTracking()
            .Where(a => a.PharmacyOrderId == request.PharmacyOrderId
                        && a.OrderedConceptId == orderedConceptId
                        && a.ProposedConceptId == request.AlternativeConceptId
                        && a.Status == SubstitutionAcknowledgementStatus.Acknowledged)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync(cancellationToken);

        InterchangeApplication application;

        try
        {
            application = InterchangeApplication.Record(
                request.PharmacyOrderId,
                orderedConceptId,
                request.AlternativeConceptId,
                evaluation.MedicationAlternativeId!.Value,
                userId,
                clock.UtcNow,
                evaluation.OrderedDose,
                evaluation.OrderedDoseUnitItemId,
                evaluation.MappedDose,
                evaluation.MappedDoseUnitItemId,
                evaluation.InterchangeDoseMappingId,
                request.ReasonItemId,
                acknowledgementId,
                evaluation.UnmetConditions.Count > 0,
                request.OutsideProtocolReason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Interchange.Invalid", ex.Message));
        }

        dbContext.InterchangeApplications.Add(application);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(application.Id);
    }

    /// <summary>
    /// Raises HIS-097's request if nobody has. Returns whether this call created it, so the message
    /// can tell a pharmacist who just asked from one who is still waiting.
    /// </summary>
    private static async Task<bool> EnsureAcknowledgementRequestedAsync(
        IApplicationDbContext dbContext,
        ApplyTherapeuticInterchangeCommand request,
        Guid orderedConceptId,
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var pending = await dbContext.SubstitutionAcknowledgements.AsNoTracking()
            .AnyAsync(
                a => a.PharmacyOrderId == request.PharmacyOrderId
                     && a.OrderedConceptId == orderedConceptId
                     && a.ProposedConceptId == request.AlternativeConceptId
                     && a.Status == SubstitutionAcknowledgementStatus.Pending,
                cancellationToken);

        if (pending)
            return false;

        dbContext.SubstitutionAcknowledgements.Add(SubstitutionAcknowledgement.Request(
            request.PharmacyOrderId,
            orderedConceptId,
            request.AlternativeConceptId,
            MedicationAlternativeType.TherapeuticInterchange,
            userId,
            now,
            request.ReasonItemId));

        return true;
    }

    private static async Task<Guid?> FacilityOfAsync(
        IApplicationDbContext dbContext, Guid pharmacyLocationId, CancellationToken cancellationToken) =>
        await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == pharmacyLocationId)
            .Join(dbContext.Warehouses.AsNoTracking(), l => l.WarehouseId, w => w.Id, (l, w) => w.FacilityId)
            .FirstOrDefaultAsync(cancellationToken);
}

// ---- Governing the protocol ----------------------------------------------------------------------

public sealed record SaveInterchangeProtocolCommand(
    Guid MedicationAlternativeId,
    decimal? DoseConversionFactor,
    IReadOnlyList<InterchangeConditionInput>? Conditions = null,
    IReadOnlyList<InterchangeDoseMappingInput>? DoseMappings = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:substitution:govern";

    public string EntityName => "MedicationAlternative";

    public string? EntityId => MedicationAlternativeId.ToString();
}

public sealed record InterchangeConditionInput(InterchangeConditionType ConditionType, int? NumericValue, string? Notes);

public sealed record InterchangeDoseMappingInput(
    decimal OrderedDose,
    Guid OrderedDoseUnitItemId,
    decimal AlternativeDose,
    Guid AlternativeDoseUnitItemId,
    string? Notes);

public sealed class SaveInterchangeProtocolCommandValidator : AbstractValidator<SaveInterchangeProtocolCommand>
{
    public SaveInterchangeProtocolCommandValidator()
    {
        RuleFor(x => x.MedicationAlternativeId).NotEmpty();
        RuleFor(x => x.DoseConversionFactor).GreaterThan(0).When(x => x.DoseConversionFactor is not null);
        RuleForEach(x => x.DoseMappings).ChildRules(mapping =>
        {
            mapping.RuleFor(m => m.OrderedDose).GreaterThan(0);
            mapping.RuleFor(m => m.AlternativeDose).GreaterThan(0);
            mapping.RuleFor(m => m.OrderedDoseUnitItemId).NotEmpty();
            mapping.RuleFor(m => m.AlternativeDoseUnitItemId).NotEmpty();
        });
    }
}

/// <summary>
/// Writes the protocol onto an approved interchange (spec §40). On
/// <c>pharmacy:substitution:govern</c>, the same grant HIS-097 put the substitution rules behind:
/// saying one molecule may replace another, and at what dose, is a therapeutics-committee decision.
/// </summary>
public sealed class SaveInterchangeProtocolCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SaveInterchangeProtocolCommand, Result>
{
    public async Task<Result> Handle(SaveInterchangeProtocolCommand request, CancellationToken cancellationToken)
    {
        var alternative = await dbContext.MedicationAlternatives
            .FirstOrDefaultAsync(a => a.Id == request.MedicationAlternativeId, cancellationToken);

        if (alternative is null)
            return Result.Failure(Error.NotFound("MedicationAlternative.NotFound", "That alternative no longer exists."));

        if (alternative.AlternativeType is not MedicationAlternativeType.TherapeuticInterchange)
        {
            return Result.Failure(Error.Validation(
                "MedicationAlternative.NotAnInterchange",
                "A protocol governs a therapeutic interchange. A generic or brand alternative is a different decision."));
        }

        try
        {
            alternative.SetDoseConversionFactor(request.DoseConversionFactor);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("MedicationAlternative.InvalidFactor", ex.Message));
        }

        // Replaced wholesale: the conditions and the mappings are one clinical statement, and a
        // partial edit is how half of last month's protocol survives into this month's.
        var existingConditions = await dbContext.InterchangeConditions
            .Where(c => c.MedicationAlternativeId == alternative.Id)
            .ToListAsync(cancellationToken);

        var existingMappings = await dbContext.InterchangeDoseMappings
            .Where(m => m.MedicationAlternativeId == alternative.Id)
            .ToListAsync(cancellationToken);

        dbContext.InterchangeConditions.RemoveRange(existingConditions);
        dbContext.InterchangeDoseMappings.RemoveRange(existingMappings);

        // Soft delete turns a removal into an update, so the old rows and the new ones would collide
        // inside one batch -- the same delete-then-insert-with-a-save-between the nutrition
        // components already do.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            foreach (var condition in request.Conditions ?? [])
            {
                dbContext.InterchangeConditions.Add(InterchangeCondition.Create(
                    alternative.Id, condition.ConditionType, condition.NumericValue, condition.Notes));
            }

            foreach (var mapping in request.DoseMappings ?? [])
            {
                dbContext.InterchangeDoseMappings.Add(InterchangeDoseMapping.Create(
                    alternative.Id, mapping.OrderedDose, mapping.OrderedDoseUnitItemId,
                    mapping.AlternativeDose, mapping.AlternativeDoseUnitItemId, mapping.Notes));
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Interchange.InvalidProtocol", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Reading -------------------------------------------------------------------------------------

public sealed record InterchangeProtocolsQuery(Guid MedicationConceptId)
    : IQuery<Result<IReadOnlyList<InterchangeProtocolDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:substitution:read";
}

public sealed class InterchangeProtocolsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<InterchangeProtocolsQuery, Result<IReadOnlyList<InterchangeProtocolDto>>>
{
    public async Task<Result<IReadOnlyList<InterchangeProtocolDto>>> Handle(
        InterchangeProtocolsQuery request, CancellationToken cancellationToken)
    {
        var alternatives = await dbContext.MedicationAlternatives.AsNoTracking()
            .Where(a => a.IsActive
                        && a.MedicationConceptId == request.MedicationConceptId
                        && a.AlternativeType == MedicationAlternativeType.TherapeuticInterchange)
            .ToListAsync(cancellationToken);

        if (alternatives.Count == 0)
            return Result.Success<IReadOnlyList<InterchangeProtocolDto>>([]);

        var alternativeIds = alternatives.Select(a => a.Id).ToList();

        var conditions = await dbContext.InterchangeConditions.AsNoTracking()
            .Where(c => alternativeIds.Contains(c.MedicationAlternativeId))
            .ToListAsync(cancellationToken);

        var mappings = await dbContext.InterchangeDoseMappings.AsNoTracking()
            .Where(m => alternativeIds.Contains(m.MedicationAlternativeId))
            .ToListAsync(cancellationToken);

        var conceptIds = alternatives
            .SelectMany(a => new[] { a.MedicationConceptId, a.AlternativeConceptId })
            .Distinct()
            .ToList();

        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.GenericNameEn, cancellationToken);

        var unitIds = mappings
            .SelectMany(m => new[] { m.OrderedDoseUnitItemId, m.AlternativeDoseUnitItemId })
            .Distinct()
            .ToList();

        var units = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => unitIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var dtos = alternatives
            .OrderBy(a => a.Rank)
            .Select(alternative => new InterchangeProtocolDto(
                alternative.Id,
                alternative.MedicationConceptId,
                concepts.GetValueOrDefault(alternative.MedicationConceptId) ?? string.Empty,
                alternative.AlternativeConceptId,
                concepts.GetValueOrDefault(alternative.AlternativeConceptId) ?? string.Empty,
                alternative.Rank,
                alternative.RequiresPrescriberApproval,
                alternative.DoseConversionFactor,
                alternative.Notes,
                conditions
                    .Where(c => c.MedicationAlternativeId == alternative.Id)
                    .OrderBy(c => c.ConditionType)
                    .Select(c => new InterchangeConditionDto(c.Id, c.ConditionType, c.NumericValue, c.Describe(), c.Notes))
                    .ToList(),
                mappings
                    .Where(m => m.MedicationAlternativeId == alternative.Id)
                    .OrderBy(m => m.OrderedDose)
                    .Select(m => new InterchangeDoseMappingDto(
                        m.Id,
                        m.OrderedDose,
                        m.OrderedDoseUnitItemId,
                        units.GetValueOrDefault(m.OrderedDoseUnitItemId),
                        m.AlternativeDose,
                        m.AlternativeDoseUnitItemId,
                        units.GetValueOrDefault(m.AlternativeDoseUnitItemId),
                        m.Notes))
                    .ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<InterchangeProtocolDto>>(dtos);
    }
}

/// <summary>What the protocol makes of one proposed interchange on one order, before it is applied.</summary>
public sealed record EvaluateInterchangeQuery(Guid PharmacyOrderId, Guid AlternativeConceptId)
    : IQuery<Result<InterchangeEvaluationDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:substitution:read";
}

public sealed class EvaluateInterchangeQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<EvaluateInterchangeQuery, Result<InterchangeEvaluationDto>>
{
    public async Task<Result<InterchangeEvaluationDto>> Handle(
        EvaluateInterchangeQuery request, CancellationToken cancellationToken)
    {
        var facilityId = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.Id == request.PharmacyOrderId)
            .Join(dbContext.PharmacyLocations.AsNoTracking(), o => o.PharmacyLocationId, l => l.Id, (o, l) => l.WarehouseId)
            .Join(dbContext.Warehouses.AsNoTracking(), w => w, w => w.Id, (_, w) => w.FacilityId)
            .FirstOrDefaultAsync(cancellationToken);

        var evaluation = await InterchangeProtocolGate.EvaluateAsync(
            dbContext,
            request.PharmacyOrderId,
            request.AlternativeConceptId,
            facilityId,
            DateOnly.FromDateTime(clock.UtcNow.UtcDateTime),
            cancellationToken);

        // A dose is read with its unit: "10 → 20" is a number a pharmacist cannot act on.
        var unitIds = new[] { evaluation.OrderedDoseUnitItemId, evaluation.MappedDoseUnitItemId }
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var units = unitIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => unitIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        return Result.Success(evaluation with
        {
            OrderedDoseUnitName = evaluation.OrderedDoseUnitItemId is { } ordered ? units.GetValueOrDefault(ordered) : null,
            MappedDoseUnitName = evaluation.MappedDoseUnitItemId is { } mapped ? units.GetValueOrDefault(mapped) : null,
        });
    }
}

/// <summary>Ordered versus dispensed, at concept level, for one order.</summary>
public sealed record OrderInterchangesQuery(Guid PharmacyOrderId)
    : IQuery<Result<IReadOnlyList<InterchangeApplicationDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:substitution:read";
}

public sealed record InterchangeApplicationDto(
    Guid Id,
    Guid PharmacyOrderId,
    Guid OrderedConceptId,
    string OrderedConceptName,
    Guid DispensedConceptId,
    string DispensedConceptName,
    decimal? OrderedDose,
    decimal? MappedDose,
    bool WasOutsideProtocol,
    string? OutsideProtocolReason,
    Guid? SubstitutionAcknowledgementId,
    Guid? ReasonItemId,
    string? ReasonName,
    Guid AppliedByUserId,
    string? AppliedByName,
    DateTimeOffset AppliedAt);

public sealed class OrderInterchangesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<OrderInterchangesQuery, Result<IReadOnlyList<InterchangeApplicationDto>>>
{
    public async Task<Result<IReadOnlyList<InterchangeApplicationDto>>> Handle(
        OrderInterchangesQuery request, CancellationToken cancellationToken)
    {
        var applications = await dbContext.InterchangeApplications.AsNoTracking()
            .Where(a => a.PharmacyOrderId == request.PharmacyOrderId)
            .ToListAsync(cancellationToken);

        if (applications.Count == 0)
            return Result.Success<IReadOnlyList<InterchangeApplicationDto>>([]);

        var conceptIds = applications
            .SelectMany(a => new[] { a.OrderedConceptId, a.DispensedConceptId })
            .Distinct()
            .ToList();

        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.GenericNameEn, cancellationToken);

        var reasonIds = applications.Select(a => a.ReasonItemId).OfType<Guid>().Distinct().ToList();

        var reasons = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => reasonIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var userIds = applications.Select(a => a.AppliedByUserId).Distinct().ToList();

        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        var dtos = applications
            .OrderByDescending(a => a.AppliedAt)
            .Select(a => new InterchangeApplicationDto(
                a.Id,
                a.PharmacyOrderId,
                a.OrderedConceptId,
                concepts.GetValueOrDefault(a.OrderedConceptId) ?? string.Empty,
                a.DispensedConceptId,
                concepts.GetValueOrDefault(a.DispensedConceptId) ?? string.Empty,
                a.OrderedDose,
                a.MappedDose,
                a.WasOutsideProtocol,
                a.OutsideProtocolReason,
                a.SubstitutionAcknowledgementId,
                a.ReasonItemId,
                a.ReasonItemId is { } reason ? reasons.GetValueOrDefault(reason) : null,
                a.AppliedByUserId,
                users.GetValueOrDefault(a.AppliedByUserId),
                a.AppliedAt))
            .ToList();

        return Result.Success<IReadOnlyList<InterchangeApplicationDto>>(dtos);
    }
}
