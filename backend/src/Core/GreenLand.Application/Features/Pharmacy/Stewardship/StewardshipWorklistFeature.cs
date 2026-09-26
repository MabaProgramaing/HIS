using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Stewardship;

// ---- The stewardship worklist and dashboard (spec §23; HIS-089) ---------------------------------
//
// A stewardship round is a list of patients on antimicrobials and, for each, the one question worth
// asking today: is the culture back and nobody has narrowed it, has this been intravenous longer
// than it needed to be, is the course past what was planned, is the review due.
//
// The list is deliberately built from the course records rather than from the orders alone. An
// amended order (HIS-082) starts a new version of the request without restarting the therapy, and
// days of therapy have to keep counting across that; counting order rows would restart the clock
// every time a dose changed.

public sealed record StewardshipWorklistRowDto(
    Guid PharmacyOrderId,
    Guid CourseId,
    Guid PatientId,
    string PatientName,
    string? Mrn,
    Guid? WardId,
    string? WardName,
    string MedicationDisplay,
    Guid? MedicationConceptId,
    AntimicrobialRestrictionLevel AntimicrobialLevel,
    MedicationRoute Route,
    DateOnly StartDate,
    int DaysOfTherapy,
    DateOnly ReviewDueDate,
    bool ReviewDue,
    int? PlannedDurationDays,
    bool DurationExceeded,
    bool HasIndication,
    Guid? IndicationItemId,
    string? IndicationName,
    bool HasCultureResult,
    bool DeEscalationOpportunity,
    bool IntravenousToOralCandidate,
    Guid? OralEquivalentConceptId,
    string? OralEquivalentName,
    bool IsAuthorized,
    bool RequiresAuthorization);

/// <param name="PatientDays">Occupied bed-days in the window; the denominator, and zero of them is no rate at all rather than a rate of zero.</param>
public sealed record StewardshipDashboardDto(
    DateOnly WindowStart,
    DateOnly WindowEnd,
    int PatientDays,
    int TotalDaysOfTherapy,
    decimal DaysOfTherapyPerThousandPatientDays,
    int CourseCount,
    int RestrictedCourseCount,
    decimal RestrictedSharePercent,
    decimal? MedianAuthorizationHours,
    int AuthorizationCount,
    int StewardshipInterventionCount,
    int AcceptedInterventionCount,
    decimal? InterventionAcceptancePercent,
    IReadOnlyList<StewardshipAgentUseDto> ByAgent);

public sealed record StewardshipAgentUseDto(
    Guid? MedicationConceptId,
    string MedicationDisplay,
    AntimicrobialRestrictionLevel AntimicrobialLevel,
    int DaysOfTherapy,
    decimal PerThousandPatientDays);

// ---- Worklist -----------------------------------------------------------------------------------

/// <param name="WardId">One ward, or every ward the pharmacy serves when null.</param>
[CrossFacilityByDesign(
    "NOT SETTLED (HIS-150). This reads across facilities today and nobody has decided that it should. It is an ordinary read over people, money or analytics, so the likely correct answer is IFacilityScopedReportQuery -- but making that change alters behaviour and is the follow-on, not this classification pass. Counted by FacilityScopeCoverageTests so it cannot be quietly forgotten.",
    Pending = true)]
public sealed record StewardshipWorklistQuery(Guid? WardId = null, Guid? FacilityId = null)
    : IQuery<Result<IReadOnlyList<StewardshipWorklistRowDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:stewardship:read";
}

public sealed class StewardshipWorklistQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock, IAntimicrobialPolicyResolver policies)
    : IRequestHandler<StewardshipWorklistQuery, Result<IReadOnlyList<StewardshipWorklistRowDto>>>
{
    public async Task<Result<IReadOnlyList<StewardshipWorklistRowDto>>> Handle(
        StewardshipWorklistQuery request, CancellationToken cancellationToken)
    {
        var policy = await policies.ResolveAsync(request.FacilityId, cancellationToken);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var courses = await dbContext.AntimicrobialCourses.AsNoTracking()
            .Where(c => c.StopDate == null)
            .ToListAsync(cancellationToken);

        if (courses.Count == 0)
            return Result.Success<IReadOnlyList<StewardshipWorklistRowDto>>([]);

        var orderIds = courses.Select(c => c.PharmacyOrderId).ToList();

        var orders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => orderIds.Contains(o.Id))
            .Select(o => new
            {
                o.Id,
                o.PatientId,
                o.MedicationDisplay,
                o.MedicationConceptId,
                o.Route,
                o.Status,
            })
            .ToListAsync(cancellationToken);

        var orderById = orders.ToDictionary(o => o.Id);

        var conceptIds = orders.Where(o => o.MedicationConceptId is not null)
            .Select(o => o.MedicationConceptId!.Value).Distinct().ToList();

        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .Select(c => new { c.Id, c.AntimicrobialLevel, c.OralEquivalentConceptId, c.GenericNameEn, c.StrengthDisplay })
            .ToListAsync(cancellationToken);

        var conceptById = concepts.ToDictionary(c => c.Id);

        var oralIds = concepts.Where(c => c.OralEquivalentConceptId is not null)
            .Select(c => c.OralEquivalentConceptId!.Value).Distinct().ToList();

        var oralNames = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => oralIds.Contains(c.Id))
            .Select(c => new { c.Id, c.GenericNameEn })
            .ToDictionaryAsync(c => c.Id, c => c.GenericNameEn, cancellationToken);

        var patientIds = courses.Select(c => c.PatientId).Distinct().ToList();

        var patients = await dbContext.Patients.AsNoTracking()
            .Where(p => patientIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name.FirstName, p.Name.LastName, p.Mrn })
            .ToListAsync(cancellationToken);

        var patientById = patients.ToDictionary(p => p.Id);

        // Where the patient is, so a round can be walked ward by ward.
        var admissions = await dbContext.Admissions.AsNoTracking()
            .Where(a => a.Status == AdmissionStatus.Active && patientIds.Contains(a.PatientId))
            .Select(a => new { a.PatientId, a.WardId })
            .ToListAsync(cancellationToken);

        var wardByPatient = admissions
            .GroupBy(a => a.PatientId)
            .ToDictionary(g => g.Key, g => g.First().WardId);

        var wardIds = wardByPatient.Values.Distinct().ToList();

        var wardNames = await dbContext.Wards.AsNoTracking()
            .Where(w => wardIds.Contains(w.Id))
            .Select(w => new { w.Id, w.NameEn })
            .ToDictionaryAsync(w => w.Id, w => w.NameEn, cancellationToken);

        var indicationIds = courses.Where(c => c.IndicationItemId is not null)
            .Select(c => c.IndicationItemId!.Value).Distinct().ToList();

        var indicationNames = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => indicationIds.Contains(i.Id))
            .Select(i => new { i.Id, i.NameEn })
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var authorizedOrderIds = (await dbContext.PharmacyAuthorizationRequests.AsNoTracking()
                .Where(r => r.PharmacyOrderId != null && orderIds.Contains(r.PharmacyOrderId!.Value))
                .ToListAsync(cancellationToken))
            .Where(r => r.Authorizes)
            .Select(r => r.PharmacyOrderId!.Value)
            .ToHashSet();

        var rows = new List<StewardshipWorklistRowDto>();

        foreach (var course in courses)
        {
            if (!orderById.TryGetValue(course.PharmacyOrderId, out var order))
                continue;

            // A cancelled or rejected order is not therapy, whatever the course row still says.
            if (order.Status is PharmacyOrderStatus.Cancelled or PharmacyOrderStatus.Rejected)
                continue;

            wardByPatient.TryGetValue(course.PatientId, out var wardId);

            if (request.WardId is { } filter && wardId != filter)
                continue;

            var concept = order.MedicationConceptId is { } conceptId && conceptById.TryGetValue(conceptId, out var found)
                ? found
                : null;

            var daysOfTherapy = StewardshipMath.DaysOfTherapy(course.StartDate, course.StopDate, course.StartDate, today);
            var reviewDue = StewardshipMath.ReviewDue(course.StartDate, course.ReviewDueDate, policy.ReviewIntervalDays);
            var level = concept?.AntimicrobialLevel ?? AntimicrobialRestrictionLevel.NotAntimicrobial;

            patientById.TryGetValue(course.PatientId, out var patient);

            rows.Add(new StewardshipWorklistRowDto(
                order.Id,
                course.Id,
                course.PatientId,
                patient is null ? string.Empty : $"{patient.FirstName} {patient.LastName}",
                patient?.Mrn,
                wardId == Guid.Empty ? null : wardId,
                wardId != Guid.Empty && wardNames.TryGetValue(wardId, out var wardName) ? wardName : null,
                order.MedicationDisplay,
                order.MedicationConceptId,
                level,
                order.Route,
                course.StartDate,
                daysOfTherapy,
                reviewDue,
                reviewDue <= today,
                course.PlannedDurationDays,
                StewardshipMath.IsDurationExceeded(daysOfTherapy, course.PlannedDurationDays, policy.MaxDurationDays),
                course.IndicationItemId is not null,
                course.IndicationItemId,
                course.IndicationItemId is { } indicationId && indicationNames.TryGetValue(indicationId, out var indication)
                    ? indication
                    : null,
                course.CultureLaboratoryResultId is not null,
                StewardshipMath.IsDeEscalationOpportunity(course.CultureLaboratoryResultId is not null, course.IsDeEscalated),
                StewardshipMath.IsIntravenousToOralCandidate(
                    order.Route is MedicationRoute.IV,
                    concept?.OralEquivalentConceptId is not null,
                    course.IsSwitchedToOral,
                    daysOfTherapy),
                concept?.OralEquivalentConceptId,
                concept?.OralEquivalentConceptId is { } oralId && oralNames.TryGetValue(oralId, out var oralName)
                    ? oralName
                    : null,
                authorizedOrderIds.Contains(order.Id),
                AntimicrobialStewardshipGate.RequiresAuthorization(level, policy.AuthorizationThreshold)));
        }

        // The rounds order: what is overdue first, then what has been running longest.
        return Result.Success<IReadOnlyList<StewardshipWorklistRowDto>>(
            rows.OrderByDescending(r => r.DurationExceeded)
                .ThenByDescending(r => r.ReviewDue)
                .ThenByDescending(r => r.DaysOfTherapy)
                .ThenBy(r => r.PatientName)
                .ToList());
    }
}

// ---- Dashboard ----------------------------------------------------------------------------------

/// <param name="Days">How far back the window runs from today; 30 unless asked otherwise.</param>
[CrossFacilityByDesign(
    "NOT SETTLED (HIS-150). This reads across facilities today and nobody has decided that it should. It is an ordinary read over people, money or analytics, so the likely correct answer is IFacilityScopedReportQuery -- but making that change alters behaviour and is the follow-on, not this classification pass. Counted by FacilityScopeCoverageTests so it cannot be quietly forgotten.",
    Pending = true)]
public sealed record StewardshipDashboardQuery(int Days = 30, Guid? FacilityId = null)
    : IQuery<Result<StewardshipDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:stewardship:read";
}

public sealed class StewardshipDashboardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<StewardshipDashboardQuery, Result<StewardshipDashboardDto>>
{
    public async Task<Result<StewardshipDashboardDto>> Handle(
        StewardshipDashboardQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var windowEnd = DateOnly.FromDateTime(now.UtcDateTime);
        var windowStart = windowEnd.AddDays(-Math.Clamp(request.Days, 1, 365) + 1);
        var windowStartAt = new DateTimeOffset(windowStart.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        var courses = (await dbContext.AntimicrobialCourses.AsNoTracking().ToListAsync(cancellationToken))
            .Where(c => c.StartDate <= windowEnd && (c.StopDate is null || c.StopDate >= windowStart))
            .ToList();

        var orderIds = courses.Select(c => c.PharmacyOrderId).Distinct().ToList();

        var orders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => orderIds.Contains(o.Id))
            .Select(o => new { o.Id, o.MedicationDisplay, o.MedicationConceptId })
            .ToListAsync(cancellationToken);

        var orderById = orders.ToDictionary(o => o.Id);

        var conceptIds = orders.Where(o => o.MedicationConceptId is not null)
            .Select(o => o.MedicationConceptId!.Value).Distinct().ToList();

        var levelByConcept = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .Select(c => new { c.Id, c.AntimicrobialLevel })
            .ToDictionaryAsync(c => c.Id, c => c.AntimicrobialLevel, cancellationToken);

        // Patient-days: one for each day a bed was occupied inside the window. Materialised before
        // the comparison because SQLite cannot compare a DateTimeOffset (the parameter reader and
        // the compounding reader do the same).
        var admissions = (await dbContext.Admissions.AsNoTracking()
                .Select(a => new { a.PatientId, a.AdmittedAt, a.DischargedAt })
                .ToListAsync(cancellationToken))
            .Where(a => a.AdmittedAt <= now && (a.DischargedAt is null || a.DischargedAt >= windowStartAt))
            .ToList();

        var patientDays = admissions.Sum(a => StewardshipMath.DaysOfTherapy(
            DateOnly.FromDateTime(a.AdmittedAt.UtcDateTime),
            a.DischargedAt is { } discharged ? DateOnly.FromDateTime(discharged.UtcDateTime) : null,
            windowStart,
            windowEnd));

        var perCourse = courses
            .Select(c => new
            {
                Course = c,
                Order = orderById.TryGetValue(c.PharmacyOrderId, out var order) ? order : null,
                Dot = StewardshipMath.DaysOfTherapy(c.StartDate, c.StopDate, windowStart, windowEnd),
            })
            .Where(x => x.Order is not null)
            .ToList();

        var totalDot = perCourse.Sum(x => x.Dot);

        var restricted = perCourse.Count(x =>
            x.Order!.MedicationConceptId is { } conceptId
            && levelByConcept.TryGetValue(conceptId, out var level)
            && level is AntimicrobialRestrictionLevel.Restricted or AntimicrobialRestrictionLevel.ApprovalRequired);

        var byAgent = perCourse
            .GroupBy(x => new { x.Order!.MedicationConceptId, x.Order.MedicationDisplay })
            .Select(g => new StewardshipAgentUseDto(
                g.Key.MedicationConceptId,
                g.Key.MedicationDisplay,
                g.Key.MedicationConceptId is { } conceptId && levelByConcept.TryGetValue(conceptId, out var level)
                    ? level
                    : AntimicrobialRestrictionLevel.NotAntimicrobial,
                g.Sum(x => x.Dot),
                StewardshipMath.PerThousandPatientDays(g.Sum(x => x.Dot), patientDays)))
            .OrderByDescending(a => a.DaysOfTherapy)
            .Take(20)
            .ToList();

        // Authorization turnaround, in hours, for the requests decided inside the window. The median
        // rather than the mean: one request that waited over a weekend should not describe the week.
        var decided = (await dbContext.PharmacyAuthorizationRequests.AsNoTracking()
                .Where(r => r.DecidedAt != null)
                .Select(r => new { r.RequestedAt, r.DecidedAt, r.MedicationConceptId })
                .ToListAsync(cancellationToken))
            .Where(r => r.DecidedAt >= windowStartAt && r.DecidedAt <= now)
            .Where(r => r.MedicationConceptId is { } conceptId
                        && levelByConcept.ContainsKey(conceptId))
            .Select(r => (decimal)(r.DecidedAt!.Value - r.RequestedAt).TotalHours)
            .OrderBy(hours => hours)
            .ToList();

        var interventions = (await dbContext.ClinicalPharmacyInterventions.AsNoTracking()
                .Where(i => i.InterventionType == InterventionType.AntimicrobialStewardship)
                .Select(i => new { i.RaisedAt, i.Outcome })
                .ToListAsync(cancellationToken))
            .Where(i => i.RaisedAt >= windowStartAt && i.RaisedAt <= now)
            .ToList();

        var answered = interventions.Count(i => i.Outcome is not InterventionOutcome.Pending and not InterventionOutcome.Withdrawn);
        var accepted = interventions.Count(i => i.Outcome is InterventionOutcome.Accepted or InterventionOutcome.AcceptedWithModification);

        return Result.Success(new StewardshipDashboardDto(
            windowStart,
            windowEnd,
            patientDays,
            totalDot,
            StewardshipMath.PerThousandPatientDays(totalDot, patientDays),
            perCourse.Count,
            restricted,
            perCourse.Count == 0 ? 0m : Math.Round(restricted * 100m / perCourse.Count, 1),
            Median(decided),
            decided.Count,
            interventions.Count,
            accepted,
            // An unanswered intervention is not a rejected one, so the rate is over the answered.
            answered == 0 ? null : Math.Round(accepted * 100m / answered, 1),
            byAgent));
    }

    private static decimal? Median(IReadOnlyList<decimal> ordered)
    {
        if (ordered.Count == 0)
            return null;

        var middle = ordered.Count / 2;

        return Math.Round(
            ordered.Count % 2 == 1 ? ordered[middle] : (ordered[middle - 1] + ordered[middle]) / 2m,
            1);
    }
}

// ---- Recording a course ---------------------------------------------------------------------------

/// <summary>
/// Records or updates the clinical context of an antimicrobial order (spec §23): the indication from
/// the controlled list, the culture it is being treated against, and how long it is meant to run.
/// </summary>
public sealed record RecordAntimicrobialCourseCommand(
    Guid PharmacyOrderId,
    Guid? IndicationItemId = null,
    Guid? CultureLaboratoryResultId = null,
    int? PlannedDurationDays = null,
    DateOnly? StartDate = null,
    DateOnly? ReviewDueDate = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:stewardship:record";

    public string EntityName => "AntimicrobialCourse";

    public string? EntityId => PharmacyOrderId.ToString();

    public string? Summary => $"Antimicrobial course recorded for pharmacy order {PharmacyOrderId}";
}

public sealed class RecordAntimicrobialCourseCommandValidator : AbstractValidator<RecordAntimicrobialCourseCommand>
{
    public RecordAntimicrobialCourseCommandValidator()
    {
        RuleFor(x => x.PharmacyOrderId).NotEmpty();
        RuleFor(x => x.PlannedDurationDays).InclusiveBetween(1, 365).When(x => x.PlannedDurationDays is not null);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class RecordAntimicrobialCourseCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock, IAntimicrobialPolicyResolver policies)
    : IRequestHandler<RecordAntimicrobialCourseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordAntimicrobialCourseCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("PharmacyOrder.NotFound", "The requested pharmacy order does not exist."));

        var level = await AntimicrobialStewardshipGate.LevelOfAsync(dbContext, order.MedicationConceptId, cancellationToken);

        if (level is AntimicrobialRestrictionLevel.NotAntimicrobial)
        {
            return Result.Failure<Guid>(Error.Validation(
                "AntimicrobialCourse.NotAnAntimicrobial",
                "This order is not for an antimicrobial, so it has no course to record."));
        }

        if (request.IndicationItemId is { } indicationId
            && !await dbContext.ClinicalCatalogItems.AsNoTracking().AnyAsync(i => i.Id == indicationId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation(
                "AntimicrobialCourse.IndicationNotFound", "The indication is not in the catalogue."));
        }

        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var policy = await policies.ResolveAsync(null, cancellationToken);

        var course = await dbContext.AntimicrobialCourses
            .FirstOrDefaultAsync(c => c.PharmacyOrderId == request.PharmacyOrderId, cancellationToken);

        if (course is null)
        {
            course = AntimicrobialCourse.Create(order.Id, order.PatientId, request.StartDate ?? order.StartDate);
            await unitOfWork.Repository<AntimicrobialCourse>().AddAsync(course, cancellationToken);
        }

        try
        {
            course.SetContext(
                request.IndicationItemId, request.CultureLaboratoryResultId, request.PlannedDurationDays, request.Notes);

            course.ScheduleReview(
                request.ReviewDueDate ?? StewardshipMath.ReviewDue(course.StartDate, null, policy.ReviewIntervalDays));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("AntimicrobialCourse.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(course.Id);
    }
}

/// <summary>
/// Stops a course with the reason the programme counts (spec §23). A de-escalation or a switch to
/// oral also marks the old course, so the report can tell an opportunity taken from one missed.
/// </summary>
public sealed record StopAntimicrobialCourseCommand(
    Guid CourseId,
    AntimicrobialStopReason Reason,
    DateOnly? StopDate = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:stewardship:record";

    public string EntityName => "AntimicrobialCourse";

    public string? EntityId => CourseId.ToString();

    public string? Summary => $"Antimicrobial course {CourseId} stopped: {Reason}";
}

public sealed class StopAntimicrobialCourseCommandValidator : AbstractValidator<StopAntimicrobialCourseCommand>
{
    public StopAntimicrobialCourseCommandValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        RuleFor(x => x.Reason).IsInEnum();
    }
}

public sealed class StopAntimicrobialCourseCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<StopAntimicrobialCourseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(StopAntimicrobialCourseCommand request, CancellationToken cancellationToken)
    {
        var course = await dbContext.AntimicrobialCourses
            .FirstOrDefaultAsync(c => c.Id == request.CourseId, cancellationToken);

        if (course is null)
            return Result.Failure<Guid>(Error.NotFound("AntimicrobialCourse.NotFound", "The course does not exist."));

        var now = clock.UtcNow;

        try
        {
            course.Stop(request.StopDate ?? DateOnly.FromDateTime(now.UtcDateTime), request.Reason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("AntimicrobialCourse.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("AntimicrobialCourse.AlreadyStopped", ex.Message));
        }

        if (request.Reason is AntimicrobialStopReason.DeEscalated)
            course.MarkDeEscalated(now);

        if (request.Reason is AntimicrobialStopReason.SwitchedToOral)
            course.MarkSwitchedToOral(now);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(course.Id);
    }
}
