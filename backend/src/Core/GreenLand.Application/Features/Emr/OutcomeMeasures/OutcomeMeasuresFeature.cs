using FluentValidation;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.OutcomeMeasures;

public static class OutcomeMeasurePermissions
{
    public const string Read = "emr:outcome-measures:read";

    public const string Write = "emr:outcome-measures:write";

    /// <summary>Switch instruments on or off (a licensed instrument stays off until the hospital confirms its licence).</summary>
    public const string Manage = "emr:outcome-measures:manage";
}

// --- DTOs -----------------------------------------------------------------------------------------

/// <summary>An instrument's full, fixed definition (items, options, bands) and whether this hospital offers it.</summary>
public sealed record OutcomeInstrumentDto(OutcomeInstrument Definition, bool IsActive);

public sealed record OutcomeResponseDto(string ItemCode, decimal Value, string? Mode);

public sealed record OutcomeMeasureDto(
    Guid Id, Guid PatientId, Guid? EncounterId, Guid? AdmissionId, string InstrumentCode, int InstrumentVersion, string Timepoint,
    decimal? Total, IReadOnlyDictionary<string, decimal> Subscores, string? BandCode, string? ContextCode, string? Notes,
    DateTimeOffset AssessedAt, Guid AssessedBy, string? AssessedByName, IReadOnlyList<OutcomeResponseDto> Responses,
    DateTimeOffset? EnteredInErrorAt, string? EnteredInErrorReason, Guid? FollowUpId = null);

// --- requests -------------------------------------------------------------------------------------

/// <summary>
/// Records a complete administration of an instrument. The server scores it (total, subtotals, band) from the
/// answers; the client's own running total is only a preview. Taken during an admission it belongs to that
/// episode, which holds one admission and one discharge score per instrument. It belongs to the visit it was
/// taken in (the patient's open visit when none is named) and, when taken at a follow-up, to that follow-up.
/// </summary>
public sealed record RecordOutcomeMeasureCommand(
    Guid PatientId, string InstrumentCode, OutcomeTimepoint Timepoint, IReadOnlyList<OutcomeResponseDto> Responses,
    string? ContextCode = null, string? Notes = null, DateTimeOffset? AssessedAt = null, Guid? EncounterId = null,
    Guid? FollowUpId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => OutcomeMeasurePermissions.Write;
}

/// <summary>Withdraws a wrong score with a coded reason; it stays in the history, struck through, and stops counting.</summary>
public sealed record MarkOutcomeMeasureEnteredInErrorCommand(Guid Id, Guid ReasonItemId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => OutcomeMeasurePermissions.Write;
}

public sealed record SetOutcomeInstrumentActiveCommand(string InstrumentCode, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => OutcomeMeasurePermissions.Manage;
}

public sealed record ListOutcomeInstrumentsQuery : IQuery<Result<IReadOnlyList<OutcomeInstrumentDto>>>, IRequirePermission
{
    public string PermissionCode => OutcomeMeasurePermissions.Read;
}

public sealed record ListPatientOutcomeMeasuresQuery(Guid PatientId) : IQuery<Result<IReadOnlyList<OutcomeMeasureDto>>>, IRequirePermission
{
    public string PermissionCode => OutcomeMeasurePermissions.Read;
}

// --- validators -----------------------------------------------------------------------------------

public sealed class RecordOutcomeMeasureCommandValidator : AbstractValidator<RecordOutcomeMeasureCommand>
{
    public RecordOutcomeMeasureCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.InstrumentCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Timepoint).IsInEnum();
        RuleFor(x => x.Responses).NotNull();
        RuleForEach(x => x.Responses).ChildRules(r =>
        {
            r.RuleFor(x => x.ItemCode).NotEmpty().MaximumLength(32);
            r.RuleFor(x => x.Mode).MaximumLength(16);
        });
        RuleFor(x => x.ContextCode).MaximumLength(32);
        RuleFor(x => x.Notes).MaximumLength(OutcomeMeasure.MaxNotesLength);
    }
}

public sealed class MarkOutcomeMeasureEnteredInErrorCommandValidator : AbstractValidator<MarkOutcomeMeasureEnteredInErrorCommand>
{
    public MarkOutcomeMeasureEnteredInErrorCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty();
    }
}

public sealed class SetOutcomeInstrumentActiveCommandValidator : AbstractValidator<SetOutcomeInstrumentActiveCommand>
{
    public SetOutcomeInstrumentActiveCommandValidator() => RuleFor(x => x.InstrumentCode).NotEmpty().MaximumLength(32);
}

// --- shared ---------------------------------------------------------------------------------------

public static class OutcomeMeasureCatalog
{
    /// <summary>Whether the hospital offers the instrument: its setting, else its default (off when it needs a licence).</summary>
    public static async Task<bool> IsActiveAsync(IApplicationDbContext dbContext, OutcomeInstrument instrument, CancellationToken cancellationToken) =>
        await dbContext.OutcomeInstrumentSettings.AsNoTracking()
            .Where(s => s.InstrumentCode == instrument.Code)
            .Select(s => (bool?)s.IsActive)
            .FirstOrDefaultAsync(cancellationToken) ?? instrument.DefaultActive;

    internal static Error UnknownInstrument(string code) =>
        Error.NotFound("OutcomeMeasure.UnknownInstrument", $"'{code}' is not an outcome instrument.");

    /// <summary>Subtotals recomputed from the stored answers with the instrument's definition.</summary>
    internal static IReadOnlyDictionary<string, decimal> Subscores(string instrumentCode, IReadOnlyCollection<OutcomeMeasureResponse> responses)
    {
        var instrument = OutcomeInstruments.Find(instrumentCode);
        if (instrument is null || instrument.Subscores.Count == 0)
            return new Dictionary<string, decimal>();

        var values = responses.ToDictionary(r => r.ItemCode, r => r.Value);
        return instrument.Subscores.ToDictionary(s => s.Code, s => s.ItemCodes.Sum(code => values.GetValueOrDefault(code)));
    }
}

// --- handlers -------------------------------------------------------------------------------------

public sealed class RecordOutcomeMeasureCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordOutcomeMeasureCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordOutcomeMeasureCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        if (OutcomeInstruments.Find(request.InstrumentCode) is not { } instrument)
            return Result.Failure<Guid>(OutcomeMeasureCatalog.UnknownInstrument(request.InstrumentCode));

        if (!await OutcomeMeasureCatalog.IsActiveAsync(dbContext, instrument, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict(
                "OutcomeMeasure.InstrumentInactive", $"{instrument.ShortName} is switched off for this hospital."));

        if (!await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken))
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        var now = clock.UtcNow;
        var assessedAt = request.AssessedAt ?? now;
        if (assessedAt > now.AddMinutes(5))
            return Result.Failure<Guid>(Error.Validation("OutcomeMeasure.InTheFuture", "An outcome measure cannot be taken in the future."));

        var encounterId = request.EncounterId;
        if (encounterId is { } named)
        {
            if (!await dbContext.Encounters.AsNoTracking().AnyAsync(e => e.Id == named && e.PatientId == request.PatientId, cancellationToken))
                return Result.Failure<Guid>(Error.Validation("OutcomeMeasure.EncounterNotThePatients", "The visit is not this patient's."));
        }
        else
        {
            encounterId = await OpenVisitAsync(request.PatientId, cancellationToken);
        }

        if (request.FollowUpId is { } followUpId)
        {
            var followUp = await dbContext.FollowUps.AsNoTracking()
                .Where(f => f.Id == followUpId && f.PatientId == request.PatientId)
                .Select(f => new { f.Status })
                .FirstOrDefaultAsync(cancellationToken);

            if (followUp is null)
                return Result.Failure<Guid>(Error.Validation("OutcomeMeasure.FollowUpNotThePatients", "The follow-up is not this patient's."));

            if (followUp.Status == FollowUpStatus.Cancelled)
                return Result.Failure<Guid>(Error.Conflict("OutcomeMeasure.FollowUpCancelled", "The follow-up was cancelled."));
        }

        var admissionId = await EpisodeAsync(request.PatientId, request.Timepoint, cancellationToken);

        if (admissionId is not null && request.Timepoint is OutcomeTimepoint.Admission or OutcomeTimepoint.Discharge)
        {
            var taken = await dbContext.OutcomeMeasures.AsNoTracking().AnyAsync(m =>
                m.AdmissionId == admissionId && m.InstrumentCode == instrument.Code && m.Timepoint == request.Timepoint
                && m.EnteredInErrorAt == null, cancellationToken);

            if (taken)
                return Result.Failure<Guid>(Error.Conflict(
                    "OutcomeMeasure.TimepointTaken",
                    $"This admission already has a {request.Timepoint.ToString().ToLowerInvariant()} {instrument.ShortName}. "
                    + "Mark it entered in error to record it again."));
        }

        OutcomeMeasure measure;
        try
        {
            measure = OutcomeMeasure.Record(
                request.PatientId, instrument, request.Timepoint,
                [.. request.Responses.Select(r => new OutcomeResponse(r.ItemCode, r.Value, string.IsNullOrWhiteSpace(r.Mode) ? null : r.Mode))],
                userId, assessedAt, encounterId, admissionId,
                string.IsNullOrWhiteSpace(request.ContextCode) ? null : request.ContextCode, request.Notes, request.FollowUpId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("OutcomeMeasure.Invalid", ex.Message));
        }

        await unitOfWork.Repository<OutcomeMeasure>().AddAsync(measure, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(measure.Id);
    }

    /// <summary>The visit in progress (the most recent, should there be more than one).</summary>
    private async Task<Guid?> OpenVisitAsync(Guid patientId, CancellationToken cancellationToken)
    {
        var open = await dbContext.Encounters.AsNoTracking()
            .Where(e => e.PatientId == patientId && e.Status == EncounterStatus.InProgress)
            .Select(e => new { e.Id, e.StartedAt })
            .ToListAsync(cancellationToken);

        return open.OrderByDescending(e => e.StartedAt).Select(e => (Guid?)e.Id).FirstOrDefault();
    }

    /// <summary>
    /// The admission the measure belongs to: the current one; or, for a discharge or follow-up score taken after
    /// the patient left, the most recent one. Outside any admission (outpatient rehabilitation) there is none.
    /// </summary>
    private async Task<Guid?> EpisodeAsync(Guid patientId, OutcomeTimepoint timepoint, CancellationToken cancellationToken)
    {
        var active = await dbContext.Admissions.AsNoTracking()
            .Where(a => a.PatientId == patientId && a.Status == AdmissionStatus.Active)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (active is not null || timepoint is OutcomeTimepoint.Admission or OutcomeTimepoint.Interim)
            return active;

        var discharged = await dbContext.Admissions.AsNoTracking()
            .Where(a => a.PatientId == patientId && a.Status == AdmissionStatus.Discharged && a.DischargedAt != null)
            .Select(a => new { a.Id, a.DischargedAt })
            .ToListAsync(cancellationToken);

        return discharged.OrderByDescending(a => a.DischargedAt).Select(a => (Guid?)a.Id).FirstOrDefault();
    }
}

public sealed class MarkOutcomeMeasureEnteredInErrorCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<MarkOutcomeMeasureEnteredInErrorCommand, Result>
{
    public async Task<Result> Handle(MarkOutcomeMeasureEnteredInErrorCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var measure = await dbContext.OutcomeMeasures.FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken);
        if (measure is null)
            return Result.Failure(EnteredInError.NotFound("OutcomeMeasure", request.Id));

        var reason = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(dbContext, request.ReasonItemId, EnteredInError.ReasonCatalog, cancellationToken);
        if (reason.IsFailure)
            return Result.Failure(reason.FirstError);

        try
        {
            measure.MarkEnteredInError(userId, clock.UtcNow, request.ReasonItemId, reason.Value);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(EnteredInError.AlreadyWithdrawn(ex.Message));
        }

        unitOfWork.Repository<OutcomeMeasure>().Update(measure);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class SetOutcomeInstrumentActiveCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetOutcomeInstrumentActiveCommand, Result>
{
    public async Task<Result> Handle(SetOutcomeInstrumentActiveCommand request, CancellationToken cancellationToken)
    {
        if (OutcomeInstruments.Find(request.InstrumentCode) is not { } instrument)
            return Result.Failure(OutcomeMeasureCatalog.UnknownInstrument(request.InstrumentCode));

        var setting = await dbContext.OutcomeInstrumentSettings.FirstOrDefaultAsync(s => s.InstrumentCode == instrument.Code, cancellationToken);

        if (setting is null)
        {
            await unitOfWork.Repository<OutcomeInstrumentSetting>().AddAsync(OutcomeInstrumentSetting.Create(instrument.Code, request.IsActive), cancellationToken);
        }
        else
        {
            setting.SetActive(request.IsActive);
            unitOfWork.Repository<OutcomeInstrumentSetting>().Update(setting);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class ListOutcomeInstrumentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOutcomeInstrumentsQuery, Result<IReadOnlyList<OutcomeInstrumentDto>>>
{
    public async Task<Result<IReadOnlyList<OutcomeInstrumentDto>>> Handle(ListOutcomeInstrumentsQuery request, CancellationToken cancellationToken)
    {
        var settings = await dbContext.OutcomeInstrumentSettings.AsNoTracking()
            .ToDictionaryAsync(s => s.InstrumentCode, s => s.IsActive, cancellationToken);

        return Result.Success<IReadOnlyList<OutcomeInstrumentDto>>(
            [.. OutcomeInstruments.All.Select(i => new OutcomeInstrumentDto(i, settings.TryGetValue(i.Code, out var on) ? on : i.DefaultActive))]);
    }
}

public sealed class ListPatientOutcomeMeasuresQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPatientOutcomeMeasuresQuery, Result<IReadOnlyList<OutcomeMeasureDto>>>
{
    public async Task<Result<IReadOnlyList<OutcomeMeasureDto>>> Handle(ListPatientOutcomeMeasuresQuery request, CancellationToken cancellationToken)
    {
        var measures = await dbContext.OutcomeMeasures.AsNoTracking()
            .Include(m => m.Responses)
            .Where(m => m.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);

        var userIds = measures.Select(m => m.AssessedBy).Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}".Trim(), cancellationToken);

        return Result.Success<IReadOnlyList<OutcomeMeasureDto>>(
        [
            .. measures
                .OrderByDescending(m => m.AssessedAt)
                .Select(m => new OutcomeMeasureDto(
                    m.Id, m.PatientId, m.EncounterId, m.AdmissionId, m.InstrumentCode, m.InstrumentVersion, m.Timepoint.ToString(), m.Total,
                    OutcomeMeasureCatalog.Subscores(m.InstrumentCode, m.Responses), m.BandCode, m.ContextCode, m.Notes, m.AssessedAt,
                    m.AssessedBy, users.GetValueOrDefault(m.AssessedBy),
                    [.. m.Responses.OrderBy(r => r.ItemCode, StringComparer.Ordinal).Select(r => new OutcomeResponseDto(r.ItemCode, r.Value, r.Mode))],
                    m.EnteredInErrorAt, m.EnteredInErrorReason, m.FollowUpId)),
        ]);
    }
}

public sealed class OutcomeMeasureRecordedDomainEventHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : INotificationHandler<DomainEventNotification<OutcomeMeasureRecordedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<OutcomeMeasureRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        // A profile instrument (Modified Ashworth) has no total; the timeline says how much was graded instead.
        var summary = domainEvent.Total is { } value
            ? new TimelineSummary(
                "outcomeMeasureRecorded",
                $"{domainEvent.Instrument} recorded: {Format(value)}",
                Text: new Dictionary<string, string?> { ["instrument"] = domainEvent.Instrument, ["total"] = Format(value) })
            : new TimelineSummary(
                "outcomeProfileRecorded",
                $"{domainEvent.Instrument} recorded: {domainEvent.GradedItems} graded",
                Text: new Dictionary<string, string?> { ["instrument"] = domainEvent.Instrument, ["count"] = domainEvent.GradedItems.ToString(System.Globalization.CultureInfo.InvariantCulture) });

        dbContext.ClinicalTimelineEvents.Add(ClinicalTimelineEvent.Create(
            domainEvent.PatientId,
            ClinicalTimelineEventTypes.OutcomeMeasureRecorded,
            clock.UtcNow,
            summary,
            nameof(OutcomeMeasure),
            domainEvent.OutcomeMeasureId,
            domainEvent.EncounterId));

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static string Format(decimal value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
}
