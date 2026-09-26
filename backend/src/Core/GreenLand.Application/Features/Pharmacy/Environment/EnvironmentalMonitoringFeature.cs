using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Environment;

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record EnvironmentalLimitDto(
    Guid Id,
    EnvironmentalParameter Parameter,
    decimal? Minimum,
    decimal? Maximum);

public sealed record CleanRoomWorkAreaDto(
    Guid Id,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    string Code,
    string NameEn,
    string? NameAr,
    int? IsoClass,
    int ReadingValidityMinutes,
    bool BlocksReleaseWithoutReading,
    bool IsActive,
    DateTimeOffset? LastReadingAt,
    bool? LastReadingWithinLimits,
    bool HasOpenExcursion,
    IReadOnlyList<EnvironmentalLimitDto> Limits);

public sealed record EnvironmentalReadingValueDto(
    EnvironmentalParameter Parameter,
    decimal Value,
    bool IsBreach,
    decimal? Minimum,
    decimal? Maximum);

public sealed record EnvironmentalReadingDto(
    Guid Id,
    Guid CleanRoomWorkAreaId,
    string WorkAreaCode,
    DateTimeOffset RecordedAt,
    Guid RecordedByUserId,
    string? RecordedByName,
    bool IsWithinLimits,
    string? Notes,
    IReadOnlyList<EnvironmentalReadingValueDto> Values);

public sealed record EnvironmentalExcursionPreparationDto(
    Guid Id,
    Guid CompoundedPreparationId,
    string BatchNumber,
    PreparationStatus StatusAtSweep,
    PreparationStatus CurrentStatus,
    bool WasQuarantined);

public sealed record EnvironmentalExcursionDto(
    Guid Id,
    Guid CleanRoomWorkAreaId,
    string WorkAreaCode,
    string WorkAreaName,
    string ExcursionNumber,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    EnvironmentalExcursionDecision Decision,
    Guid? DecidedByUserId,
    string? DecidedByName,
    DateTimeOffset? DecidedAt,
    string? DecisionNotes,
    IReadOnlyList<EnvironmentalExcursionPreparationDto> Preparations);

/// <summary>What recording a reading did beyond storing it, so the screen can say so without re-reading.</summary>
public sealed record EnvironmentalReadingOutcomeDto(
    Guid ReadingId,
    bool IsWithinLimits,
    Guid? OpenedExcursionId,
    Guid? ClosedExcursionId,
    string? ExcursionNumber,
    int PreparationsSwept);

public sealed record EnvironmentalLimitInput(
    EnvironmentalParameter Parameter,
    decimal? Minimum,
    decimal? Maximum);

public sealed record EnvironmentalReadingInput(
    EnvironmentalParameter Parameter,
    decimal Value);

// ---- Governing the areas -------------------------------------------------------------------------

public sealed record CreateCleanRoomWorkAreaCommand(
    Guid PharmacyLocationId,
    string Code,
    string NameEn,
    string? NameAr = null,
    int? IsoClass = null,
    int ReadingValidityMinutes = 720,
    bool BlocksReleaseWithoutReading = false,
    IReadOnlyList<EnvironmentalLimitInput>? Limits = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:environment:govern";

    public string EntityName => "CleanRoomWorkArea";
}

public sealed record UpdateCleanRoomWorkAreaCommand(
    Guid Id,
    string NameEn,
    string? NameAr = null,
    int? IsoClass = null,
    int ReadingValidityMinutes = 720,
    bool BlocksReleaseWithoutReading = false,
    bool IsActive = true,
    IReadOnlyList<EnvironmentalLimitInput>? Limits = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:environment:govern";

    public string EntityName => "CleanRoomWorkArea";

    public string? EntityId => Id.ToString();
}

public sealed class CreateCleanRoomWorkAreaCommandValidator : AbstractValidator<CreateCleanRoomWorkAreaCommand>
{
    public CreateCleanRoomWorkAreaCommandValidator()
    {
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameAr).MaximumLength(200);
        RuleFor(x => x.IsoClass).InclusiveBetween(1, 9).When(x => x.IsoClass is not null);
        RuleFor(x => x.ReadingValidityMinutes).InclusiveBetween(1, 10080);
        RuleForEach(x => x.Limits).Must(HaveABound)
            .WithMessage("A limit needs a minimum, a maximum, or both.");
    }

    internal static bool HaveABound(EnvironmentalLimitInput limit) =>
        limit.Minimum is not null || limit.Maximum is not null;
}

public sealed class UpdateCleanRoomWorkAreaCommandValidator : AbstractValidator<UpdateCleanRoomWorkAreaCommand>
{
    public UpdateCleanRoomWorkAreaCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameAr).MaximumLength(200);
        RuleFor(x => x.IsoClass).InclusiveBetween(1, 9).When(x => x.IsoClass is not null);
        RuleFor(x => x.ReadingValidityMinutes).InclusiveBetween(1, 10080);
        RuleForEach(x => x.Limits).Must(CreateCleanRoomWorkAreaCommandValidator.HaveABound)
            .WithMessage("A limit needs a minimum, a maximum, or both.");
    }
}

/// <summary>
/// Configuring what a clean-room area is and what it is allowed to be (spec §34).
///
/// <para>
/// <b>A new area does not block releases.</b> Switching monitoring on for an area that has never had
/// a reading recorded would stop the IV room the same morning, for batches made exactly as they were
/// made yesterday. The facility turns the gate on when it is ready to feed it.
/// </para>
/// </summary>
public sealed class CleanRoomWorkAreaCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<CreateCleanRoomWorkAreaCommand, Result<Guid>>,
        IRequestHandler<UpdateCleanRoomWorkAreaCommand, Result>
{
    public async Task<Result<Guid>> Handle(CreateCleanRoomWorkAreaCommand request, CancellationToken cancellationToken)
    {
        var locationExists = await dbContext.PharmacyLocations.AsNoTracking()
            .AnyAsync(l => l.Id == request.PharmacyLocationId, cancellationToken);

        if (!locationExists)
            return Result.Failure<Guid>(Error.NotFound("CleanRoomWorkArea.NoLocation", "That pharmacy location does not exist."));

        var code = request.Code.Trim().ToUpperInvariant();

        var duplicate = await dbContext.CleanRoomWorkAreas.AsNoTracking()
            .AnyAsync(a => a.PharmacyLocationId == request.PharmacyLocationId && a.Code == code, cancellationToken);

        if (duplicate)
            return Result.Failure<Guid>(Error.Conflict("CleanRoomWorkArea.Duplicate", $"This location already has a work area coded '{code}'."));

        CleanRoomWorkArea area;

        try
        {
            area = CleanRoomWorkArea.Create(
                request.PharmacyLocationId, code, request.NameEn, request.NameAr, request.IsoClass,
                request.ReadingValidityMinutes, request.BlocksReleaseWithoutReading);

            foreach (var limit in request.Limits ?? [])
                area.SetLimit(limit.Parameter, limit.Minimum, limit.Maximum);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CleanRoomWorkArea.Invalid", ex.Message));
        }

        await unitOfWork.Repository<CleanRoomWorkArea>().AddAsync(area, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(area.Id);
    }

    public async Task<Result> Handle(UpdateCleanRoomWorkAreaCommand request, CancellationToken cancellationToken)
    {
        var area = await dbContext.CleanRoomWorkAreas
            .Include(a => a.Limits)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (area is null)
            return Result.Failure(Error.NotFound("CleanRoomWorkArea.NotFound", "That work area no longer exists."));

        try
        {
            area.Reconfigure(
                request.NameEn, request.NameAr, request.IsoClass,
                request.ReadingValidityMinutes, request.BlocksReleaseWithoutReading, request.IsActive);

            // The area came from a query, so a brand-new limit hung off it would be inferred Modified
            // and its insert would become an update of a row nothing ever wrote (HIS-104,
            // docs/backend/Shared/ef-tracking.md). Which parameters it already had says which rows
            // are new.
            var existing = area.Limits.Select(l => l.Parameter).ToHashSet();

            foreach (var limit in request.Limits ?? [])
            {
                var row = area.SetLimit(limit.Parameter, limit.Minimum, limit.Maximum);

                if (existing.Add(limit.Parameter))
                    dbContext.EnvironmentalLimits.Add(row);
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("CleanRoomWorkArea.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Recording a reading -------------------------------------------------------------------------

public sealed record RecordEnvironmentalReadingCommand(
    Guid CleanRoomWorkAreaId,
    IReadOnlyList<EnvironmentalReadingInput> Values,
    string? Notes = null)
    : ICommand<Result<EnvironmentalReadingOutcomeDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:environment:record";

    public string EntityName => "EnvironmentalReading";

    public string? EntityId => CleanRoomWorkAreaId.ToString();
}

public sealed class RecordEnvironmentalReadingCommandValidator : AbstractValidator<RecordEnvironmentalReadingCommand>
{
    public RecordEnvironmentalReadingCommandValidator()
    {
        RuleFor(x => x.CleanRoomWorkAreaId).NotEmpty();
        RuleFor(x => x.Values).NotEmpty().WithMessage("A reading with no values is not a reading.");
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Values)
            .Must(values => values is null || values.Select(v => v.Parameter).Distinct().Count() == values.Count)
            .WithMessage("Each parameter may be read once per reading.");
    }
}

/// <summary>
/// The moment somebody writes down what the gauges said (spec §34), and everything that follows.
///
/// <para>
/// A breach opens an excursion if one is not already open; a within-limits reading closes the open
/// one. Both then sweep the preparations the window covers — the sweep runs again at closing because
/// a batch compounded after the alarm and before the room recovered is exactly what a one-shot sweep
/// would miss.
/// </para>
/// </summary>
public sealed class RecordEnvironmentalReadingCommandHandler(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<RecordEnvironmentalReadingCommand, Result<EnvironmentalReadingOutcomeDto>>
{
    public async Task<Result<EnvironmentalReadingOutcomeDto>> Handle(
        RecordEnvironmentalReadingCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<EnvironmentalReadingOutcomeDto>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var area = await dbContext.CleanRoomWorkAreas
            .Include(a => a.Limits)
            .FirstOrDefaultAsync(a => a.Id == request.CleanRoomWorkAreaId, cancellationToken);

        if (area is null)
            return Result.Failure<EnvironmentalReadingOutcomeDto>(
                Error.NotFound("CleanRoomWorkArea.NotFound", "That work area no longer exists."));

        if (!area.IsActive)
            return Result.Failure<EnvironmentalReadingOutcomeDto>(
                Error.Conflict("CleanRoomWorkArea.Inactive", "That work area is no longer in use."));

        var now = clock.UtcNow;

        EnvironmentalReading reading;

        try
        {
            reading = EnvironmentalReading.Record(
                area,
                request.Values.Select(v => (v.Parameter, v.Value)).ToList(),
                userId,
                now,
                request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<EnvironmentalReadingOutcomeDto>(Error.Validation("EnvironmentalReading.Invalid", ex.Message));
        }

        await unitOfWork.Repository<EnvironmentalReading>().AddAsync(reading, cancellationToken);

        var open = await LoadOpenExcursionAsync(area.Id, cancellationToken);

        Guid? opened = null;
        Guid? closed = null;
        var swept = 0;

        if (!reading.IsWithinLimits)
        {
            if (open is null)
            {
                var start = await LastGoodReadingAtAsync(area.Id, now, cancellationToken) ?? now;

                open = EnvironmentalExcursion.Open(
                    area.Id,
                    await documentNumberGenerator.GenerateAsync(EnvironmentalMonitoring.ExcursionDocumentKey, cancellationToken),
                    reading.Id,
                    start);

                await unitOfWork.Repository<EnvironmentalExcursion>().AddAsync(open, cancellationToken);
                opened = open.Id;
            }

            swept = await SweepAsync(open, area.Id, now, cancellationToken);
        }
        else if (open is not null)
        {
            open.Close(reading.Id, now);
            closed = open.Id;
            swept = await SweepAsync(open, area.Id, now, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new EnvironmentalReadingOutcomeDto(
            reading.Id, reading.IsWithinLimits, opened, closed, open?.ExcursionNumber, swept));
    }

    private Task<EnvironmentalExcursion?> LoadOpenExcursionAsync(Guid areaId, CancellationToken cancellationToken) =>
        dbContext.EnvironmentalExcursions
            .Include(e => e.Preparations)
            .FirstOrDefaultAsync(e => e.CleanRoomWorkAreaId == areaId && e.EndedAt == null, cancellationToken);

    /// <summary>
    /// When the area was last known to be in specification. With no such reading there is no such
    /// moment, and the caller starts the window at the breach instead — the release gate is what
    /// covers the unmonitored history, by refusing any batch no valid reading covers.
    /// </summary>
    private async Task<DateTimeOffset?> LastGoodReadingAtAsync(Guid areaId, DateTimeOffset before, CancellationToken cancellationToken)
    {
        // Materialised before ordering: SQLite cannot order by DateTimeOffset, and the test suite
        // runs on it. Readings for one area are a handful a day, so this stays small.
        var times = await dbContext.EnvironmentalReadings.AsNoTracking()
            .Where(r => r.CleanRoomWorkAreaId == areaId && r.IsWithinLimits)
            .Select(r => r.RecordedAt)
            .ToListAsync(cancellationToken);

        return times.Where(t => t <= before).OrderByDescending(t => t).Select(t => (DateTimeOffset?)t).FirstOrDefault();
    }

    private async Task<int> SweepAsync(
        EnvironmentalExcursion excursion, Guid areaId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var until = excursion.EndedAt ?? now;

        // Same materialise-then-compare reason as above. Scoped to the area, so this is the batches
        // one hood made, not the hospital's.
        var candidates = await dbContext.CompoundedPreparations.AsNoTracking()
            .Where(p => p.CleanRoomWorkAreaId == areaId)
            .Select(p => new { p.Id, p.BatchNumber, p.PreparedAt, p.Status })
            .ToListAsync(cancellationToken);

        var added = 0;

        foreach (var candidate in candidates.Where(c => c.PreparedAt >= excursion.StartedAt && c.PreparedAt <= until))
        {
            if (excursion.Sweep(candidate.Id, candidate.BatchNumber, candidate.Status) is { } row)
            {
                // The excursion this hangs off is usually one we just read, and a child handed to a
                // tracked parent is inferred Modified rather than Added -- so say Add outright
                // (HIS-104, docs/backend/Shared/ef-tracking.md). A no-op when the parent is new.
                dbContext.EnvironmentalExcursionPreparations.Add(row);
                added++;
            }
        }

        return added;
    }
}

// ---- The release gate ----------------------------------------------------------------------------

/// <summary>Why a release was refused on environmental grounds, or <see cref="None"/>.</summary>
public enum EnvironmentalReleaseRefusal
{
    None = 0,

    /// <summary>No reading covers the moment this batch was compounded.</summary>
    NoValidReading = 1,

    /// <summary>The batch is inside an excursion window nobody has judged yet.</summary>
    UndecidedExcursion = 2,
}

public sealed record EnvironmentalReleaseVerdict(
    EnvironmentalReleaseRefusal Refusal,
    string? Message = null,
    DateTimeOffset? LastReadingAt = null,
    string? ExcursionNumber = null)
{
    public bool IsAllowed => Refusal is EnvironmentalReleaseRefusal.None;

    public static readonly EnvironmentalReleaseVerdict Allowed = new(EnvironmentalReleaseRefusal.None);
}

/// <summary>
/// The question a release asks about the room (spec §34). One service, the way
/// <c>IColdChainGate</c> and <c>IOutpatientRefillGate</c> are, so the compounding handler asks rather
/// than re-derives.
/// </summary>
public interface IEnvironmentalReleaseGate
{
    Task<EnvironmentalReleaseVerdict> EvaluateAsync(Guid preparationId, CancellationToken cancellationToken);
}

public sealed class EnvironmentalReleaseGate(IApplicationDbContext dbContext) : IEnvironmentalReleaseGate
{
    public async Task<EnvironmentalReleaseVerdict> EvaluateAsync(Guid preparationId, CancellationToken cancellationToken)
    {
        var preparation = await dbContext.CompoundedPreparations.AsNoTracking()
            .Where(p => p.Id == preparationId)
            .Select(p => new { p.CleanRoomWorkAreaId, p.PreparedAt })
            .FirstOrDefaultAsync(cancellationToken);

        // A batch made on an open bench has no monitored area, and a batch recorded before this
        // existed has none either. Neither is evidence of a bad room, so neither is refused: the
        // gate is a check on what is monitored, not a retrospective condemnation of what is not.
        if (preparation?.CleanRoomWorkAreaId is not { } areaId)
            return EnvironmentalReleaseVerdict.Allowed;

        var area = await dbContext.CleanRoomWorkAreas.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == areaId, cancellationToken);

        if (area is null || !area.BlocksReleaseWithoutReading)
            return EnvironmentalReleaseVerdict.Allowed;

        // Materialised, then compared in memory: SQLite will not translate a DateTimeOffset
        // comparison, and the test suite runs on it.
        var windows = await dbContext.EnvironmentalExcursions.AsNoTracking()
            .Where(e => e.CleanRoomWorkAreaId == areaId && e.Decision != EnvironmentalExcursionDecision.Quarantined)
            .Select(e => new { e.ExcursionNumber, e.StartedAt, e.EndedAt, e.Decision })
            .ToListAsync(cancellationToken);

        var covering = windows
            .Where(w => preparation.PreparedAt >= w.StartedAt && (w.EndedAt is not { } ended || preparation.PreparedAt <= ended))
            .ToList();

        // An undecided excursion covering the batch is the strongest refusal: somebody already knows
        // the room was wrong and has not yet said what that means for this work.
        if (covering.FirstOrDefault(w => w.Decision is EnvironmentalExcursionDecision.Pending) is { } pending)
        {
            return new EnvironmentalReleaseVerdict(
                EnvironmentalReleaseRefusal.UndecidedExcursion,
                $"Excursion {pending.ExcursionNumber} covers the time this batch was compounded and has not been judged yet.",
                ExcursionNumber: pending.ExcursionNumber);
        }

        // A released one is cover in its own right. A pharmacist who has looked at the numbers for
        // that window and accepted them is a stronger statement than a gauge, and without this a
        // batch made before the area ever gave a within-limits reading would stay refused forever
        // however the excursion was judged. (A quarantine decision needs no branch here: it already
        // moved the batch out of AwaitingCheck, so the entity refuses the release on its own.)
        if (covering.Any(w => w.Decision is EnvironmentalExcursionDecision.Released))
            return EnvironmentalReleaseVerdict.Allowed;

        // Only within-limits readings count as cover, and there is deliberately no separate refusal
        // for "a reading covers it but the room was bad". Every out-of-limits reading opens or joins
        // an excursion, so the excursion is the single place that judgement lives; refusing again on
        // the raw reading would overrule a pharmacist who has already released the excursion on the
        // same evidence.
        var readings = await dbContext.EnvironmentalReadings.AsNoTracking()
            .Where(r => r.CleanRoomWorkAreaId == areaId)
            .Select(r => new { r.RecordedAt, r.IsWithinLimits })
            .ToListAsync(cancellationToken);

        var covered = readings.Any(r =>
            r.IsWithinLimits
            && r.RecordedAt <= preparation.PreparedAt
            && preparation.PreparedAt <= r.RecordedAt.AddMinutes(area.ReadingValidityMinutes));

        if (!covered)
        {
            var last = readings.Count == 0 ? (DateTimeOffset?)null : readings.Max(r => r.RecordedAt);

            return new EnvironmentalReleaseVerdict(
                EnvironmentalReleaseRefusal.NoValidReading,
                $"No within-limits environmental reading for {area.Code} covers the time this batch was compounded.",
                last);
        }

        return EnvironmentalReleaseVerdict.Allowed;
    }
}

// ---- Deciding an excursion -----------------------------------------------------------------------

public sealed record RecordEnvironmentalExcursionDecisionCommand(
    Guid ExcursionId,
    EnvironmentalExcursionDecision Decision,
    Guid? ReasonItemId = null,
    string? Notes = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:environment:decide";

    public string EntityName => "EnvironmentalExcursion";

    public string? EntityId => ExcursionId.ToString();
}

public sealed class RecordEnvironmentalExcursionDecisionCommandValidator
    : AbstractValidator<RecordEnvironmentalExcursionDecisionCommand>
{
    public RecordEnvironmentalExcursionDecisionCommandValidator()
    {
        RuleFor(x => x.ExcursionId).NotEmpty();
        RuleFor(x => x.Decision).NotEqual(EnvironmentalExcursionDecision.Pending);
        RuleFor(x => x.ReasonItemId).NotEmpty()
            .When(x => x.Decision is EnvironmentalExcursionDecision.Quarantined)
            .WithMessage("Holding a batch needs a coded reason.");
        RuleFor(x => x.Notes).NotEmpty()
            .When(x => x.Decision is EnvironmentalExcursionDecision.Quarantined)
            .WithMessage("Holding a batch needs the assessment that justifies it.");
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

/// <summary>
/// The pharmacist's judgement on what an out-of-specification room means for the work done in it
/// (spec §34).
///
/// <para>
/// Releasing does not release the batches — it lifts the environmental hold and leaves each batch to
/// its own independent check, which is a different control and belongs to a different pharmacist.
/// Quarantining moves them, and says so per batch.
/// </para>
/// </summary>
public sealed class RecordEnvironmentalExcursionDecisionCommandHandler(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<RecordEnvironmentalExcursionDecisionCommand, Result>
{
    public async Task<Result> Handle(
        RecordEnvironmentalExcursionDecisionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var excursion = await dbContext.EnvironmentalExcursions
            .Include(e => e.Preparations)
            .FirstOrDefaultAsync(e => e.Id == request.ExcursionId, cancellationToken);

        if (excursion is null)
            return Result.Failure(Error.NotFound("EnvironmentalExcursion.NotFound", "That excursion no longer exists."));

        if (request.Decision is EnvironmentalExcursionDecision.Quarantined)
        {
            var reasonValid = request.ReasonItemId is { } reasonId
                && await dbContext.ClinicalCatalogItems.AsNoTracking()
                    .AnyAsync(i => i.Id == reasonId && i.IsActive, cancellationToken);

            if (!reasonValid)
                return Result.Failure(Error.Validation("EnvironmentalExcursion.InvalidReason", "The selected reason is not a valid catalog entry."));
        }

        try
        {
            excursion.Decide(request.Decision, userId, clock.UtcNow, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("EnvironmentalExcursion.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("EnvironmentalExcursion.AlreadyDecided", ex.Message));
        }

        if (request.Decision is EnvironmentalExcursionDecision.Quarantined && request.ReasonItemId is { } reason)
        {
            var ids = excursion.Preparations.Select(p => p.CompoundedPreparationId).ToList();

            var preparations = await dbContext.CompoundedPreparations
                .Where(p => ids.Contains(p.Id))
                .ToListAsync(cancellationToken);

            foreach (var preparation in preparations)
            {
                // A rejected batch already carries a pharmacist's coded reason and a destroyed one is
                // gone; overwriting either with "the room was out of specification" would replace a
                // more specific record with a less specific one.
                if (preparation.Status is not (PreparationStatus.AwaitingCheck or PreparationStatus.Released))
                    continue;

                preparation.Quarantine(reason, request.Notes);

                excursion.Preparations
                    .First(p => p.CompoundedPreparationId == preparation.Id)
                    .MarkQuarantined();
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Reading -------------------------------------------------------------------------------------

public sealed record CleanRoomWorkAreasQuery(Guid? PharmacyLocationId = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<CleanRoomWorkAreaDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:environment:read";
}

public sealed class CleanRoomWorkAreasQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<CleanRoomWorkAreasQuery, Result<IReadOnlyList<CleanRoomWorkAreaDto>>>
{
    public async Task<Result<IReadOnlyList<CleanRoomWorkAreaDto>>> Handle(
        CleanRoomWorkAreasQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CleanRoomWorkAreas.AsNoTracking().Include(a => a.Limits).AsQueryable();

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(a => a.PharmacyLocationId == locationId);

        if (!request.IncludeInactive)
            query = query.Where(a => a.IsActive);

        var areas = await query.ToListAsync(cancellationToken);

        if (areas.Count == 0)
            return Result.Success<IReadOnlyList<CleanRoomWorkAreaDto>>([]);

        var areaIds = areas.Select(a => a.Id).ToList();

        var locationIds = areas.Select(a => a.PharmacyLocationId).Distinct().ToList();
        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        // Materialised, then reduced in memory: the latest reading per area is a DateTimeOffset
        // comparison the SQLite provider will not translate.
        var readings = await dbContext.EnvironmentalReadings.AsNoTracking()
            .Where(r => areaIds.Contains(r.CleanRoomWorkAreaId))
            .Select(r => new { r.CleanRoomWorkAreaId, r.RecordedAt, r.IsWithinLimits })
            .ToListAsync(cancellationToken);

        var latest = readings
            .GroupBy(r => r.CleanRoomWorkAreaId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.RecordedAt).First());

        var openExcursions = await dbContext.EnvironmentalExcursions.AsNoTracking()
            .Where(e => areaIds.Contains(e.CleanRoomWorkAreaId) && e.EndedAt == null)
            .Select(e => e.CleanRoomWorkAreaId)
            .ToListAsync(cancellationToken);

        var open = openExcursions.ToHashSet();

        var dtos = areas
            .OrderBy(a => a.Code, StringComparer.OrdinalIgnoreCase)
            .Select(area => new CleanRoomWorkAreaDto(
                area.Id,
                area.PharmacyLocationId,
                locations.GetValueOrDefault(area.PharmacyLocationId) ?? string.Empty,
                area.Code,
                area.NameEn,
                area.NameAr,
                area.IsoClass,
                area.ReadingValidityMinutes,
                area.BlocksReleaseWithoutReading,
                area.IsActive,
                latest.TryGetValue(area.Id, out var last) ? last.RecordedAt : null,
                latest.TryGetValue(area.Id, out var within) ? within.IsWithinLimits : null,
                open.Contains(area.Id),
                area.Limits
                    .OrderBy(l => l.Parameter)
                    .Select(l => new EnvironmentalLimitDto(l.Id, l.Parameter, l.Minimum, l.Maximum))
                    .ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<CleanRoomWorkAreaDto>>(dtos);
    }
}

public sealed record EnvironmentalReadingsQuery(Guid? CleanRoomWorkAreaId = null, int Limit = 100)
    : IQuery<Result<IReadOnlyList<EnvironmentalReadingDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:environment:read";
}

public sealed class EnvironmentalReadingsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<EnvironmentalReadingsQuery, Result<IReadOnlyList<EnvironmentalReadingDto>>>
{
    public async Task<Result<IReadOnlyList<EnvironmentalReadingDto>>> Handle(
        EnvironmentalReadingsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.EnvironmentalReadings.AsNoTracking().Include(r => r.Values).AsQueryable();

        if (request.CleanRoomWorkAreaId is { } areaId)
            query = query.Where(r => r.CleanRoomWorkAreaId == areaId);

        // Ordered after materialising, then trimmed: see the note in the areas query.
        var readings = (await query.ToListAsync(cancellationToken))
            .OrderByDescending(r => r.RecordedAt)
            .Take(request.Limit <= 0 ? 100 : request.Limit)
            .ToList();

        if (readings.Count == 0)
            return Result.Success<IReadOnlyList<EnvironmentalReadingDto>>([]);

        var areaIds = readings.Select(r => r.CleanRoomWorkAreaId).Distinct().ToList();
        var areas = await dbContext.CleanRoomWorkAreas.AsNoTracking()
            .Where(a => areaIds.Contains(a.Id))
            .Include(a => a.Limits)
            .ToDictionaryAsync(a => a.Id, a => a, cancellationToken);

        var userIds = readings.Select(r => r.RecordedByUserId).Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        var dtos = readings.Select(reading =>
        {
            var area = areas.GetValueOrDefault(reading.CleanRoomWorkAreaId);

            return new EnvironmentalReadingDto(
                reading.Id,
                reading.CleanRoomWorkAreaId,
                area?.Code ?? string.Empty,
                reading.RecordedAt,
                reading.RecordedByUserId,
                users.GetValueOrDefault(reading.RecordedByUserId),
                reading.IsWithinLimits,
                reading.Notes,
                reading.Values
                    .OrderBy(v => v.Parameter)
                    .Select(value =>
                    {
                        var limit = area?.Limits.FirstOrDefault(l => l.Parameter == value.Parameter);

                        return new EnvironmentalReadingValueDto(
                            value.Parameter, value.Value, value.IsBreach, limit?.Minimum, limit?.Maximum);
                    })
                    .ToList());
        }).ToList();

        return Result.Success<IReadOnlyList<EnvironmentalReadingDto>>(dtos);
    }
}

public sealed record EnvironmentalExcursionsQuery(
    bool PendingOnly = true, Guid? CleanRoomWorkAreaId = null, int Limit = 100)
    : IQuery<Result<IReadOnlyList<EnvironmentalExcursionDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:environment:read";
}

public sealed class EnvironmentalExcursionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<EnvironmentalExcursionsQuery, Result<IReadOnlyList<EnvironmentalExcursionDto>>>
{
    public async Task<Result<IReadOnlyList<EnvironmentalExcursionDto>>> Handle(
        EnvironmentalExcursionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.EnvironmentalExcursions.AsNoTracking().Include(e => e.Preparations).AsQueryable();

        if (request.PendingOnly)
            query = query.Where(e => e.Decision == EnvironmentalExcursionDecision.Pending);

        if (request.CleanRoomWorkAreaId is { } areaId)
            query = query.Where(e => e.CleanRoomWorkAreaId == areaId);

        var excursions = (await query.ToListAsync(cancellationToken))
            .OrderByDescending(e => e.StartedAt)
            .Take(request.Limit <= 0 ? 100 : request.Limit)
            .ToList();

        if (excursions.Count == 0)
            return Result.Success<IReadOnlyList<EnvironmentalExcursionDto>>([]);

        var areaIds = excursions.Select(e => e.CleanRoomWorkAreaId).Distinct().ToList();
        var areas = await dbContext.CleanRoomWorkAreas.AsNoTracking()
            .Where(a => areaIds.Contains(a.Id))
            .Select(a => new { a.Id, a.Code, a.NameEn })
            .ToDictionaryAsync(a => a.Id, a => a, cancellationToken);

        var preparationIds = excursions.SelectMany(e => e.Preparations).Select(p => p.CompoundedPreparationId).Distinct().ToList();
        var statuses = await dbContext.CompoundedPreparations.AsNoTracking()
            .Where(p => preparationIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Status })
            .ToDictionaryAsync(p => p.Id, p => p.Status, cancellationToken);

        var userIds = excursions.Select(e => e.DecidedByUserId).OfType<Guid>().Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        var dtos = excursions.Select(excursion =>
        {
            var area = areas.GetValueOrDefault(excursion.CleanRoomWorkAreaId);

            return new EnvironmentalExcursionDto(
                excursion.Id,
                excursion.CleanRoomWorkAreaId,
                area?.Code ?? string.Empty,
                area?.NameEn ?? string.Empty,
                excursion.ExcursionNumber,
                excursion.StartedAt,
                excursion.EndedAt,
                excursion.Decision,
                excursion.DecidedByUserId,
                excursion.DecidedByUserId is { } decidedBy ? users.GetValueOrDefault(decidedBy) : null,
                excursion.DecidedAt,
                excursion.DecisionNotes,
                excursion.Preparations
                    .OrderBy(p => p.BatchNumber, StringComparer.OrdinalIgnoreCase)
                    .Select(p => new EnvironmentalExcursionPreparationDto(
                        p.Id,
                        p.CompoundedPreparationId,
                        p.BatchNumber,
                        p.StatusAtSweep,
                        statuses.GetValueOrDefault(p.CompoundedPreparationId, p.StatusAtSweep),
                        p.WasQuarantined))
                    .ToList());
        }).ToList();

        return Result.Success<IReadOnlyList<EnvironmentalExcursionDto>>(dtos);
    }
}

/// <summary>Constants shared between the handlers and the numbering configuration.</summary>
public static class EnvironmentalMonitoring
{
    public const string ExcursionDocumentKey = "ENVEXC";
}
