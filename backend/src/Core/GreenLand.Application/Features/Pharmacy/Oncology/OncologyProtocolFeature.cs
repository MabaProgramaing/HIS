using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Oncology;

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record OncologyDoseBandDto(
    Guid Id,
    Guid MedicationConceptId,
    string MedicationName,
    OncologyDoseBasis Basis,
    decimal PlannedDose,
    decimal? MinimumDose,
    decimal? MaximumDose,
    Guid? DoseUnitOfMeasureId,
    string? DoseUnitCode,
    Guid? RouteItemId);

public sealed record OncologyProtocolDayDto(
    Guid Id,
    int DayNumber,
    string? Description,
    IReadOnlyList<OncologyDoseBandDto> Bands);

public sealed record OncologyProtocolVersionDto(
    Guid Id,
    Guid OncologyProtocolId,
    int Version,
    FormulaVersionStatus Status,
    int CycleLengthDays,
    int? NumberOfCycles,
    string? Reference,
    string? Notes,
    Guid? PublishedByUserId,
    string? PublishedByName,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? RetiredAt,
    IReadOnlyList<OncologyProtocolDayDto> Days);

public sealed record OncologyProtocolDto(
    Guid Id,
    string Code,
    string NameEn,
    string? NameAr,
    Guid? TumourGroupItemId,
    string? TumourGroupName,
    Guid? TreatmentIntentItemId,
    string? TreatmentIntentName,
    bool IsActive,
    IReadOnlyList<OncologyProtocolVersionDto> Versions);

/// <summary>One drug's dose on an order, and how the regimen judged it.</summary>
public sealed record OncologyDoseBandCheckDto(
    Guid Id,
    Guid CompoundingOrderId,
    Guid MedicationConceptId,
    string MedicationName,
    decimal OrderedDose,
    Guid? DoseUnitOfMeasureId,
    string? DoseUnitCode,
    decimal? AllowedMinimum,
    decimal? AllowedMaximum,
    OncologyDoseVerdict Verdict,
    string? Explanation,
    bool IsOffProtocol,
    bool IsResolved,
    Guid? OverrideReasonItemId,
    string? OverrideReasonName,
    Guid? OverriddenByUserId,
    string? OverriddenByName,
    DateTimeOffset? OverriddenAt,
    string? OverrideNotes,
    Guid? SecondCheckByUserId,
    string? SecondCheckByName,
    DateTimeOffset? SecondCheckAt);

public sealed record OncologyDoseBandInput(
    Guid MedicationConceptId,
    OncologyDoseBasis Basis,
    decimal PlannedDose,
    decimal? MinimumDose = null,
    decimal? MaximumDose = null,
    Guid? DoseUnitOfMeasureId = null,
    Guid? RouteItemId = null);

public sealed record OncologyProtocolDayInput(
    int DayNumber,
    string? Description,
    IReadOnlyList<OncologyDoseBandInput> Bands);

// ---- The library ---------------------------------------------------------------------------------

public sealed record SaveOncologyProtocolCommand(
    Guid? Id,
    string Code,
    string NameEn,
    string? NameAr = null,
    Guid? TumourGroupItemId = null,
    Guid? TreatmentIntentItemId = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:oncology-protocols:author";

    public string EntityName => "OncologyProtocol";

    public string? EntityId => Id?.ToString();
}

public sealed class SaveOncologyProtocolCommandValidator : AbstractValidator<SaveOncologyProtocolCommand>
{
    public SaveOncologyProtocolCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameAr).MaximumLength(200);
    }
}

public sealed class SaveOncologyProtocolCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SaveOncologyProtocolCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveOncologyProtocolCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var clash = await dbContext.OncologyProtocols.AsNoTracking()
            .AnyAsync(p => p.Code == code && (request.Id == null || p.Id != request.Id), cancellationToken);

        if (clash)
            return Result.Failure<Guid>(Error.Conflict("OncologyProtocol.Duplicate", $"A protocol coded '{code}' already exists."));

        try
        {
            if (request.Id is { } id)
            {
                var existing = await dbContext.OncologyProtocols.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

                if (existing is null)
                    return Result.Failure<Guid>(Error.NotFound("OncologyProtocol.NotFound", "That protocol no longer exists."));

                existing.Update(request.NameEn, request.NameAr, request.TumourGroupItemId, request.TreatmentIntentItemId);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(existing.Id);
            }

            var protocol = OncologyProtocol.Create(
                code, request.NameEn, request.NameAr, request.TumourGroupItemId, request.TreatmentIntentItemId);

            await unitOfWork.Repository<OncologyProtocol>().AddAsync(protocol, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(protocol.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("OncologyProtocol.Invalid", ex.Message));
        }
    }
}

public sealed record SaveOncologyProtocolVersionCommand(
    Guid OncologyProtocolId,
    Guid? VersionId,
    int CycleLengthDays,
    int? NumberOfCycles,
    string? Reference,
    string? Notes,
    IReadOnlyList<OncologyProtocolDayInput> Days)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:oncology-protocols:author";

    public string EntityName => "OncologyProtocolVersion";

    public string? EntityId => VersionId?.ToString();
}

public sealed class SaveOncologyProtocolVersionCommandValidator : AbstractValidator<SaveOncologyProtocolVersionCommand>
{
    public SaveOncologyProtocolVersionCommandValidator()
    {
        RuleFor(x => x.OncologyProtocolId).NotEmpty();
        RuleFor(x => x.CycleLengthDays).InclusiveBetween(1, 365);
        RuleFor(x => x.NumberOfCycles).GreaterThanOrEqualTo(1).When(x => x.NumberOfCycles is not null);
        RuleFor(x => x.Reference).MaximumLength(1000);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Days).NotEmpty().WithMessage("A regimen with no treatment days is not a regimen.");
        RuleForEach(x => x.Days).ChildRules(day =>
        {
            day.RuleFor(d => d.DayNumber).GreaterThanOrEqualTo(1);
            day.RuleFor(d => d.Description).MaximumLength(500);
            day.RuleFor(d => d.Bands).NotEmpty().WithMessage("A treatment day calls for at least one drug.");
        });
    }
}

/// <summary>
/// Drafts or re-drafts a regimen version (spec §35). Follows <c>SaveFormulaVersionCommand</c>'s shape
/// exactly: a published version is immutable, so editing one is refused and the caller creates the
/// next version instead.
/// </summary>
public sealed class SaveOncologyProtocolVersionCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SaveOncologyProtocolVersionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveOncologyProtocolVersionCommand request, CancellationToken cancellationToken)
    {
        var protocolExists = await dbContext.OncologyProtocols.AsNoTracking()
            .AnyAsync(p => p.Id == request.OncologyProtocolId, cancellationToken);

        if (!protocolExists)
            return Result.Failure<Guid>(Error.NotFound("OncologyProtocol.NotFound", "That protocol no longer exists."));

        var conceptIds = request.Days.SelectMany(d => d.Bands).Select(b => b.MedicationConceptId).Distinct().ToList();

        var known = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        if (known.Count != conceptIds.Count)
        {
            return Result.Failure<Guid>(Error.Validation(
                "OncologyProtocolVersion.UnknownMedication",
                "A band names a medication that is not in the catalogue."));
        }

        OncologyProtocolVersion version;

        try
        {
            if (request.VersionId is { } versionId)
            {
                var existing = await dbContext.OncologyProtocolVersions
                    .Include(v => v.Days)
                    .ThenInclude(d => d.Bands)
                    .FirstOrDefaultAsync(v => v.Id == versionId, cancellationToken);

                if (existing is null)
                    return Result.Failure<Guid>(Error.NotFound("OncologyProtocolVersion.NotFound", "That version no longer exists."));

                existing.UpdateDraft(request.CycleLengthDays, request.NumberOfCycles, request.Reference, request.Notes);

                // A draft is replaced wholesale rather than merged: the days and bands are one
                // clinical statement, and a partial edit is how half of last week's regimen survives
                // into this week's.
                var oldBands = existing.Days.SelectMany(d => d.Bands).ToList();
                dbContext.OncologyProtocolDoseBands.RemoveRange(oldBands);
                dbContext.OncologyProtocolDays.RemoveRange(existing.Days.ToList());

                version = existing;
            }
            else
            {
                var next = await dbContext.OncologyProtocolVersions.AsNoTracking()
                    .Where(v => v.OncologyProtocolId == request.OncologyProtocolId)
                    .Select(v => v.Version)
                    .ToListAsync(cancellationToken);

                version = OncologyProtocolVersion.CreateDraft(
                    request.OncologyProtocolId,
                    next.Count == 0 ? 1 : next.Max() + 1,
                    request.CycleLengthDays,
                    request.NumberOfCycles,
                    request.Reference,
                    request.Notes);

                await unitOfWork.Repository<OncologyProtocolVersion>().AddAsync(version, cancellationToken);
            }

            foreach (var dayInput in request.Days.OrderBy(d => d.DayNumber))
            {
                var day = version.AddDay(dayInput.DayNumber, dayInput.Description);

                // Stated outright rather than left to inference: on a re-draft the version is tracked
                // from a query, and a child handed to a tracked parent is inferred Modified, so its
                // insert would become an update of a row nothing ever wrote (HIS-104).
                dbContext.OncologyProtocolDays.Add(day);

                foreach (var bandInput in dayInput.Bands)
                {
                    var band = day.AddBand(
                        bandInput.MedicationConceptId, bandInput.Basis, bandInput.PlannedDose,
                        bandInput.MinimumDose, bandInput.MaximumDose, bandInput.DoseUnitOfMeasureId, bandInput.RouteItemId);

                    dbContext.OncologyProtocolDoseBands.Add(band);
                }
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("OncologyProtocolVersion.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("OncologyProtocolVersion.Immutable", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(version.Id);
    }
}

public sealed record PublishOncologyProtocolVersionCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:oncology-protocols:publish";

    public string EntityName => "OncologyProtocolVersion";

    public string? EntityId => Id.ToString();
}

public sealed record RetireOncologyProtocolVersionCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:oncology-protocols:publish";

    public string EntityName => "OncologyProtocolVersion";

    public string? EntityId => Id.ToString();
}

/// <summary>
/// Approving a regimen for treatment, and withdrawing one (spec §35). Deliberately a different grant
/// from authoring it, exactly as formula publication is: writing a cytotoxic regimen and approving it
/// are two acts.
/// </summary>
public sealed class OncologyProtocolVersionLifecycleHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<PublishOncologyProtocolVersionCommand, Result>,
        IRequestHandler<RetireOncologyProtocolVersionCommand, Result>
{
    public async Task<Result> Handle(PublishOncologyProtocolVersionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var version = await dbContext.OncologyProtocolVersions
            .Include(v => v.Days)
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (version is null)
            return Result.Failure(Error.NotFound("OncologyProtocolVersion.NotFound", "That version no longer exists."));

        var hasBands = await dbContext.OncologyProtocolDoseBands.AsNoTracking()
            .AnyAsync(b => dbContext.OncologyProtocolDays
                .Any(d => d.Id == b.OncologyProtocolDayId && d.OncologyProtocolVersionId == version.Id), cancellationToken);

        if (!hasBands)
        {
            return Result.Failure(Error.Conflict(
                "OncologyProtocolVersion.NoBands",
                "A regimen cannot be published without a dose band on at least one day -- there would be nothing to check against."));
        }

        try
        {
            version.Publish(userId, clock.UtcNow, version.Days.Count > 0);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("OncologyProtocolVersion.CannotPublish", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> Handle(RetireOncologyProtocolVersionCommand request, CancellationToken cancellationToken)
    {
        var version = await dbContext.OncologyProtocolVersions.FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (version is null)
            return Result.Failure(Error.NotFound("OncologyProtocolVersion.NotFound", "That version no longer exists."));

        try
        {
            version.Retire(clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("OncologyProtocolVersion.CannotRetire", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Placing an order in a regimen, and judging its doses ----------------------------------------

public sealed record PlaceOrderInProtocolCommand(
    Guid CompoundingOrderId,
    Guid OncologyProtocolVersionId,
    int CycleNumber,
    int DayNumber)
    : ICommand<Result<IReadOnlyList<OncologyDoseBandCheckDto>>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:prepare";

    public string EntityName => "CompoundingOrder";

    public string? EntityId => CompoundingOrderId.ToString();
}

public sealed class PlaceOrderInProtocolCommandValidator : AbstractValidator<PlaceOrderInProtocolCommand>
{
    public PlaceOrderInProtocolCommandValidator()
    {
        RuleFor(x => x.CompoundingOrderId).NotEmpty();
        RuleFor(x => x.OncologyProtocolVersionId).NotEmpty();
        RuleFor(x => x.CycleNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.DayNumber).GreaterThanOrEqualTo(1);
    }
}

/// <summary>
/// Names the regimen, cycle and day an order fulfils, and judges its doses against them (spec §35).
///
/// <para>
/// The two happen together on purpose. A placement nobody checked is a label, and a check with no
/// placement has nothing to check against; doing them in one command means the pharmacist who says
/// "cycle 3, day 8" sees immediately what that makes of the doses in front of them.
/// </para>
/// </summary>
public sealed class PlaceOrderInProtocolCommandHandler(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    IOncologyDoseBandEvaluator evaluator,
    IDateTimeProvider clock)
    : IRequestHandler<PlaceOrderInProtocolCommand, Result<IReadOnlyList<OncologyDoseBandCheckDto>>>
{
    public async Task<Result<IReadOnlyList<OncologyDoseBandCheckDto>>> Handle(
        PlaceOrderInProtocolCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.CompoundingOrders.FirstOrDefaultAsync(o => o.Id == request.CompoundingOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<IReadOnlyList<OncologyDoseBandCheckDto>>(
                Error.NotFound("CompoundingOrder.NotFound", "That compounding order no longer exists."));

        var version = await dbContext.OncologyProtocolVersions.AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == request.OncologyProtocolVersionId, cancellationToken);

        if (version is null)
            return Result.Failure<IReadOnlyList<OncologyDoseBandCheckDto>>(
                Error.NotFound("OncologyProtocolVersion.NotFound", "That protocol version no longer exists."));

        // Only a published regimen may be treated under -- the same rule a formula version carries,
        // and for the same reason.
        if (!version.IsTreatable)
        {
            return Result.Failure<IReadOnlyList<OncologyDoseBandCheckDto>>(Error.Conflict(
                "OncologyProtocolVersion.NotPublished",
                $"A '{version.Status}' protocol version cannot be treated under. Publish it first."));
        }

        if (!version.ContainsDay(request.DayNumber))
        {
            return Result.Failure<IReadOnlyList<OncologyDoseBandCheckDto>>(Error.Validation(
                "OncologyProtocolVersion.DayOutsideCycle",
                $"Day {request.DayNumber} falls outside this regimen's {version.CycleLengthDays}-day cycle."));
        }

        if (version.NumberOfCycles is { } planned && request.CycleNumber > planned)
        {
            return Result.Failure<IReadOnlyList<OncologyDoseBandCheckDto>>(Error.Validation(
                "OncologyProtocolVersion.CycleBeyondPlan",
                $"This regimen plans {planned} cycles; cycle {request.CycleNumber} is beyond it."));
        }

        try
        {
            order.PlaceInProtocol(version.Id, request.CycleNumber, request.DayNumber);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<IReadOnlyList<OncologyDoseBandCheckDto>>(Error.Validation("CompoundingOrder.InvalidPlacement", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<IReadOnlyList<OncologyDoseBandCheckDto>>(Error.Conflict("CompoundingOrder.CannotPlace", ex.Message));
        }

        // Re-judging replaces the previous verdicts outright, including any deviation already
        // recorded: a reason given for yesterday's placement does not justify today's.
        var previous = await dbContext.OncologyDoseBandChecks
            .Where(c => c.CompoundingOrderId == order.Id)
            .ToListAsync(cancellationToken);

        dbContext.OncologyDoseBandChecks.RemoveRange(previous);

        var checks = await evaluator.EvaluateAsync(order.Id, clock.UtcNow, cancellationToken);

        foreach (var check in checks)
            dbContext.OncologyDoseBandChecks.Add(check);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var dtos = await OncologyDoseBandCheckProjection.ProjectAsync(dbContext, order.Id, cancellationToken);

        return Result.Success(dtos);
    }
}

// ---- The band check ------------------------------------------------------------------------------

/// <summary>
/// Judges an order's doses against the regimen it is placed in (spec §35). One service so the
/// placement command, a re-check and any later caller all reach the same verdict.
/// </summary>
public interface IOncologyDoseBandEvaluator
{
    Task<IReadOnlyList<OncologyDoseBandCheck>> EvaluateAsync(
        Guid compoundingOrderId, DateTimeOffset asOf, CancellationToken cancellationToken);
}

public sealed class OncologyDoseBandEvaluator(IApplicationDbContext dbContext) : IOncologyDoseBandEvaluator
{
    public async Task<IReadOnlyList<OncologyDoseBandCheck>> EvaluateAsync(
        Guid compoundingOrderId, DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        // Tracked on purpose. The placement command calls this inside its own transaction, before
        // SaveChanges, so an AsNoTracking read would fetch the order as the database still has it --
        // with no protocol on it -- and return no checks at all.
        var order = await dbContext.CompoundingOrders
            .FirstOrDefaultAsync(o => o.Id == compoundingOrderId, cancellationToken);

        if (order is null || !order.IsOnProtocol)
            return [];

        var version = await dbContext.OncologyProtocolVersions.AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == order.OncologyProtocolVersionId, cancellationToken);

        if (version is null)
            return [];

        var day = await dbContext.OncologyProtocolDays.AsNoTracking()
            .FirstOrDefaultAsync(d => d.OncologyProtocolVersionId == version.Id && d.DayNumber == order.ProtocolDayNumber, cancellationToken);

        var bands = day is null
            ? []
            : await dbContext.OncologyProtocolDoseBands.AsNoTracking()
                .Where(b => b.OncologyProtocolDayId == day.Id)
                .ToListAsync(cancellationToken);

        // What the order will actually put in the bag: the recipe's quantities, scaled from the
        // version's expected yield to the batch actually requested. No new "ordered dose" field --
        // this is the number that reaches the ledger, so it is the number worth judging.
        var formulaVersion = await dbContext.CompoundingFormulaVersions.AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == order.CompoundingFormulaVersionId, cancellationToken);

        if (formulaVersion is null)
            return [];

        var ingredients = await dbContext.CompoundingFormulaIngredients.AsNoTracking()
            .Where(i => i.CompoundingFormulaVersionId == formulaVersion.Id && !i.IsBaseSolution)
            .ToListAsync(cancellationToken);

        var context = await dbContext.PreparationClinicalContexts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CompoundingOrderId == order.Id, cancellationToken);

        var results = new List<OncologyDoseBandCheck>();

        foreach (var ingredient in ingredients)
        {
            var orderedDose = ingredient.QuantityFor(formulaVersion.ExpectedYield, order.RequestedQuantity);
            var band = bands.FirstOrDefault(b => b.MedicationConceptId == ingredient.MedicationConceptId);

            if (band is null)
            {
                results.Add(OncologyDoseBandCheck.Record(
                    order.Id, ingredient.MedicationConceptId, orderedDose,
                    OncologyDoseVerdict.NoBandForThisDay, asOf,
                    doseUnitOfMeasureId: ingredient.UnitOfMeasureId));

                continue;
            }

            // Comparing two numbers in different units is how a tenfold error passes a check. When
            // the units differ the answer is "this could not be judged", named, rather than a verdict
            // nobody should trust.
            if (band.DoseUnitOfMeasureId is { } bandUnit
                && ingredient.UnitOfMeasureId is { } orderUnit
                && bandUnit != orderUnit)
            {
                results.Add(OncologyDoseBandCheck.Record(
                    order.Id, ingredient.MedicationConceptId, orderedDose,
                    OncologyDoseVerdict.CannotEvaluate, asOf, band.Id, ingredient.UnitOfMeasureId,
                    explanation: "The regimen's band and the order state this dose in different units."));

                continue;
            }

            if (band.ScaleFor(context?.BodySurfaceAreaM2, context?.WeightKg) is not { } scale || scale <= 0)
            {
                results.Add(OncologyDoseBandCheck.Record(
                    order.Id, ingredient.MedicationConceptId, orderedDose,
                    OncologyDoseVerdict.CannotEvaluate, asOf, band.Id, ingredient.UnitOfMeasureId,
                    explanation: band.Basis switch
                    {
                        OncologyDoseBasis.PerSquareMetre =>
                            "No verified body surface area is recorded for this order, so a per-square-metre band cannot be applied.",
                        OncologyDoseBasis.PerKilogram =>
                            "No weight is recorded for this order, so a per-kilogram band cannot be applied.",
                        OncologyDoseBasis.AreaUnderCurve =>
                            "AUC dosing is a governed clinical calculation; the band is recorded for reference and judged by the pharmacist.",
                        _ => "The band could not be applied to this order.",
                    }));

                continue;
            }

            var minimum = band.MinimumDose * scale;
            var maximum = band.MaximumDose * scale;

            var verdict = minimum is { } low && orderedDose < low
                ? OncologyDoseVerdict.BelowBand
                : maximum is { } high && orderedDose > high
                    ? OncologyDoseVerdict.AboveBand
                    : OncologyDoseVerdict.WithinBand;

            results.Add(OncologyDoseBandCheck.Record(
                order.Id, ingredient.MedicationConceptId, orderedDose, verdict, asOf,
                band.Id, ingredient.UnitOfMeasureId, minimum, maximum));
        }

        return results;
    }
}

/// <summary>
/// The question a chemotherapy release asks about the regimen (spec §35). A gate beside the
/// environmental one, so the compounding handler asks rather than re-derives.
/// </summary>
public interface IOncologyProtocolReleaseGate
{
    Task<Result> EvaluateAsync(Guid compoundingOrderId, CancellationToken cancellationToken);
}

public sealed class OncologyProtocolReleaseGate(IApplicationDbContext dbContext) : IOncologyProtocolReleaseGate
{
    public async Task<Result> EvaluateAsync(Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var unresolved = await dbContext.OncologyDoseBandChecks.AsNoTracking()
            .Where(c => c.CompoundingOrderId == compoundingOrderId)
            .Where(c => c.Verdict == OncologyDoseVerdict.BelowBand
                        || c.Verdict == OncologyDoseVerdict.AboveBand
                        || c.Verdict == OncologyDoseVerdict.NoBandForThisDay)
            .Where(c => c.OverrideReasonItemId == null || c.SecondCheckByUserId == null)
            .CountAsync(cancellationToken);

        // An order that was never placed in a regimen has no checks and passes: most compounding is
        // not chemotherapy, and this gate must not become a reason a nutrition bag cannot be released.
        if (unresolved == 0)
            return Result.Success();

        return Result.Failure(Error.Conflict(
            "CompoundedPreparation.OffProtocolDose",
            unresolved == 1
                ? "A dose on this order is outside the regimen and still needs a coded reason and a second pharmacist's check."
                : $"{unresolved} doses on this order are outside the regimen and still need a coded reason and a second pharmacist's check."));
    }
}

// ---- The deviation, and the second pair of eyes --------------------------------------------------

public sealed record RecordDoseDeviationCommand(
    Guid DoseBandCheckId,
    Guid ReasonItemId,
    string? Notes = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:oncology-protocols:deviate";

    public string EntityName => "OncologyDoseBandCheck";

    public string? EntityId => DoseBandCheckId.ToString();
}

public sealed record SecondCheckDoseDeviationCommand(Guid DoseBandCheckId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:release";

    public string EntityName => "OncologyDoseBandCheck";

    public string? EntityId => DoseBandCheckId.ToString();
}

public sealed class RecordDoseDeviationCommandValidator : AbstractValidator<RecordDoseDeviationCommand>
{
    public RecordDoseDeviationCommandValidator()
    {
        RuleFor(x => x.DoseBandCheckId).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty().WithMessage("A coded deviation reason is required.");
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

/// <summary>
/// Going off protocol, and having somebody else agree (spec §35).
///
/// <para>
/// Split into two commands on two different permissions because they are two acts by two people.
/// The deviation is the clinical decision; the second check is the control on it, and the entity
/// refuses a self-check outright.
/// </para>
/// </summary>
public sealed class DoseDeviationHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordDoseDeviationCommand, Result>,
        IRequestHandler<SecondCheckDoseDeviationCommand, Result>
{
    public async Task<Result> Handle(RecordDoseDeviationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var check = await dbContext.OncologyDoseBandChecks.FirstOrDefaultAsync(c => c.Id == request.DoseBandCheckId, cancellationToken);

        if (check is null)
            return Result.Failure(Error.NotFound("OncologyDoseBandCheck.NotFound", "That dose check no longer exists."));

        var reasonValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .AnyAsync(i => i.Id == request.ReasonItemId && i.IsActive, cancellationToken);

        if (!reasonValid)
            return Result.Failure(Error.Validation("OncologyDoseBandCheck.InvalidReason", "The selected reason is not a valid catalog entry."));

        try
        {
            check.RecordReason(request.ReasonItemId, userId, clock.UtcNow, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("OncologyDoseBandCheck.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("OncologyDoseBandCheck.NotOffProtocol", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> Handle(SecondCheckDoseDeviationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var check = await dbContext.OncologyDoseBandChecks.FirstOrDefaultAsync(c => c.Id == request.DoseBandCheckId, cancellationToken);

        if (check is null)
            return Result.Failure(Error.NotFound("OncologyDoseBandCheck.NotFound", "That dose check no longer exists."));

        try
        {
            check.SecondCheck(userId, clock.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("OncologyDoseBandCheck.SelfCheck", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("OncologyDoseBandCheck.CannotCheck", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Reading -------------------------------------------------------------------------------------

public sealed record OncologyProtocolsQuery(
    bool IncludeInactive = false, bool PublishedVersionsOnly = false, string? Search = null, int Limit = 100)
    : IQuery<Result<IReadOnlyList<OncologyProtocolDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:oncology-protocols:read";
}

public sealed class OncologyProtocolsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<OncologyProtocolsQuery, Result<IReadOnlyList<OncologyProtocolDto>>>
{
    public async Task<Result<IReadOnlyList<OncologyProtocolDto>>> Handle(
        OncologyProtocolsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.OncologyProtocols.AsNoTracking().AsQueryable();

        if (!request.IncludeInactive)
            query = query.Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.Code.ToLower().Contains(term)
                || p.NameEn.ToLower().Contains(term)
                || (p.NameAr != null && p.NameAr.ToLower().Contains(term)));
        }

        var protocols = await query
            .OrderBy(p => p.Code)
            .Take(request.Limit <= 0 ? 100 : request.Limit)
            .ToListAsync(cancellationToken);

        if (protocols.Count == 0)
            return Result.Success<IReadOnlyList<OncologyProtocolDto>>([]);

        var protocolIds = protocols.Select(p => p.Id).ToList();

        var versionQuery = dbContext.OncologyProtocolVersions.AsNoTracking()
            .Where(v => protocolIds.Contains(v.OncologyProtocolId));

        if (request.PublishedVersionsOnly)
            versionQuery = versionQuery.Where(v => v.Status == FormulaVersionStatus.Published);

        var versions = await versionQuery.ToListAsync(cancellationToken);
        var versionIds = versions.Select(v => v.Id).ToList();

        var days = await dbContext.OncologyProtocolDays.AsNoTracking()
            .Where(d => versionIds.Contains(d.OncologyProtocolVersionId))
            .ToListAsync(cancellationToken);

        var dayIds = days.Select(d => d.Id).ToList();

        var bands = await dbContext.OncologyProtocolDoseBands.AsNoTracking()
            .Where(b => dayIds.Contains(b.OncologyProtocolDayId))
            .ToListAsync(cancellationToken);

        var conceptIds = bands.Select(b => b.MedicationConceptId).Distinct().ToList();
        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.GenericNameEn, cancellationToken);

        var unitIds = bands.Select(b => b.DoseUnitOfMeasureId).OfType<Guid>().Distinct().ToList();
        var units = await dbContext.UnitsOfMeasure.AsNoTracking()
            .Where(u => unitIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Code, cancellationToken);

        var catalogIds = protocols.SelectMany(p => new[] { p.TumourGroupItemId, p.TreatmentIntentItemId })
            .OfType<Guid>().Distinct().ToList();

        var catalogItems = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => catalogIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var userIds = versions.Select(v => v.PublishedByUserId).OfType<Guid>().Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        var dtos = protocols.Select(protocol => new OncologyProtocolDto(
            protocol.Id,
            protocol.Code,
            protocol.NameEn,
            protocol.NameAr,
            protocol.TumourGroupItemId,
            protocol.TumourGroupItemId is { } tumour ? catalogItems.GetValueOrDefault(tumour) : null,
            protocol.TreatmentIntentItemId,
            protocol.TreatmentIntentItemId is { } intent ? catalogItems.GetValueOrDefault(intent) : null,
            protocol.IsActive,
            versions
                .Where(v => v.OncologyProtocolId == protocol.Id)
                .OrderByDescending(v => v.Version)
                .Select(version => new OncologyProtocolVersionDto(
                    version.Id,
                    version.OncologyProtocolId,
                    version.Version,
                    version.Status,
                    version.CycleLengthDays,
                    version.NumberOfCycles,
                    version.Reference,
                    version.Notes,
                    version.PublishedByUserId,
                    version.PublishedByUserId is { } publisher ? users.GetValueOrDefault(publisher) : null,
                    version.PublishedAt,
                    version.RetiredAt,
                    days
                        .Where(d => d.OncologyProtocolVersionId == version.Id)
                        .OrderBy(d => d.DayNumber)
                        .Select(day => new OncologyProtocolDayDto(
                            day.Id,
                            day.DayNumber,
                            day.Description,
                            bands
                                .Where(b => b.OncologyProtocolDayId == day.Id)
                                .Select(band => new OncologyDoseBandDto(
                                    band.Id,
                                    band.MedicationConceptId,
                                    concepts.GetValueOrDefault(band.MedicationConceptId) ?? string.Empty,
                                    band.Basis,
                                    band.PlannedDose,
                                    band.MinimumDose,
                                    band.MaximumDose,
                                    band.DoseUnitOfMeasureId,
                                    band.DoseUnitOfMeasureId is { } unit ? units.GetValueOrDefault(unit) : null,
                                    band.RouteItemId))
                                .ToList()))
                        .ToList()))
                .ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<OncologyProtocolDto>>(dtos);
    }
}

public sealed record OrderDoseBandChecksQuery(Guid CompoundingOrderId)
    : IQuery<Result<IReadOnlyList<OncologyDoseBandCheckDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

public sealed class OrderDoseBandChecksQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<OrderDoseBandChecksQuery, Result<IReadOnlyList<OncologyDoseBandCheckDto>>>
{
    public async Task<Result<IReadOnlyList<OncologyDoseBandCheckDto>>> Handle(
        OrderDoseBandChecksQuery request, CancellationToken cancellationToken) =>
        Result.Success(await OncologyDoseBandCheckProjection.ProjectAsync(dbContext, request.CompoundingOrderId, cancellationToken));
}

/// <summary>Shared by the placement command and the query, so both render a check the same way.</summary>
internal static class OncologyDoseBandCheckProjection
{
    public static async Task<IReadOnlyList<OncologyDoseBandCheckDto>> ProjectAsync(
        IApplicationDbContext dbContext, Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var checks = await dbContext.OncologyDoseBandChecks.AsNoTracking()
            .Where(c => c.CompoundingOrderId == compoundingOrderId)
            .ToListAsync(cancellationToken);

        if (checks.Count == 0)
            return [];

        var conceptIds = checks.Select(c => c.MedicationConceptId).Distinct().ToList();
        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.GenericNameEn, cancellationToken);

        var unitIds = checks.Select(c => c.DoseUnitOfMeasureId).OfType<Guid>().Distinct().ToList();
        var units = await dbContext.UnitsOfMeasure.AsNoTracking()
            .Where(u => unitIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Code, cancellationToken);

        var reasonIds = checks.Select(c => c.OverrideReasonItemId).OfType<Guid>().Distinct().ToList();
        var reasons = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => reasonIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var userIds = checks.SelectMany(c => new[] { c.OverriddenByUserId, c.SecondCheckByUserId })
            .OfType<Guid>().Distinct().ToList();

        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        return checks
            .OrderBy(c => concepts.GetValueOrDefault(c.MedicationConceptId) ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .Select(check => new OncologyDoseBandCheckDto(
                check.Id,
                check.CompoundingOrderId,
                check.MedicationConceptId,
                concepts.GetValueOrDefault(check.MedicationConceptId) ?? string.Empty,
                check.OrderedDose,
                check.DoseUnitOfMeasureId,
                check.DoseUnitOfMeasureId is { } unit ? units.GetValueOrDefault(unit) : null,
                check.AllowedMinimum,
                check.AllowedMaximum,
                check.Verdict,
                check.Explanation,
                check.IsOffProtocol,
                check.IsResolved,
                check.OverrideReasonItemId,
                check.OverrideReasonItemId is { } reason ? reasons.GetValueOrDefault(reason) : null,
                check.OverriddenByUserId,
                check.OverriddenByUserId is { } overrider ? users.GetValueOrDefault(overrider) : null,
                check.OverriddenAt,
                check.OverrideNotes,
                check.SecondCheckByUserId,
                check.SecondCheckByUserId is { } checker ? users.GetValueOrDefault(checker) : null,
                check.SecondCheckAt))
            .ToList();
    }
}
