using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Adt.Queries.GetIcuBoard;

/// <summary>
/// The critical-care board (spec §45): every bed in an ICU or HDU ward with the numbers an
/// intensivist actually rounds on -- the latest observations and how stale they are, today's fluid
/// balance, devices in place, the latest clinical scores, active infusions and unacknowledged
/// critical results. Assembled entirely from data the ward already records; the board's job is
/// density, not new capture.
/// </summary>
public sealed record GetIcuBoardQuery(Guid? WardId = null) : IQuery<Result<IReadOnlyList<IcuBoardItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:read";
}

public sealed record IcuVitalsDto(
    DateTimeOffset RecordedAt,
    decimal? TemperatureCelsius,
    int? SystolicBloodPressure,
    int? DiastolicBloodPressure,
    int? HeartRate,
    int? RespiratoryRate,
    decimal? OxygenSaturation,
    string? ConsciousnessScore);

public sealed record IcuScoreDto(string AssessmentType, decimal? Score, string? Interpretation, DateTimeOffset AssessedAt);

public sealed record IcuBoardItemDto(
    Guid AdmissionId,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    DateOnly DateOfBirth,
    string WardName,
    string CareLevel,
    string RoomCode,
    string BedCode,
    DateTimeOffset AdmittedAt,
    string? AdmittingDiagnosis,
    Guid ResponsibleProviderId,
    string? ResponsibleProviderName,
    IcuVitalsDto? LatestVitals,
    // Minutes since the last observation set -- the staleness an ICU cares about most.
    int? MinutesSinceVitals,
    // Computed over the loaded early-warning bands; null when no standard is loaded or no vitals exist.
    int? EarlyWarningScore,
    decimal FluidIntakeTodayMl,
    decimal FluidOutputTodayMl,
    IReadOnlyList<string> DevicesInPlace,
    IReadOnlyList<IcuScoreDto> LatestScores,
    int ActiveInfusionCount,
    int UnacknowledgedCriticalResultCount,
    int ActiveAlertCount);

public sealed class GetIcuBoardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetIcuBoardQuery, Result<IReadOnlyList<IcuBoardItemDto>>>
{
    public async Task<Result<IReadOnlyList<IcuBoardItemDto>>> Handle(
        GetIcuBoardQuery request, CancellationToken cancellationToken)
    {
        var rows = await (
            from admission in dbContext.Admissions.AsNoTracking()
            where admission.Status == AdmissionStatus.Active
            join ward in dbContext.Wards.AsNoTracking() on admission.WardId equals ward.Id
            where ward.CareLevel != WardCareLevel.General
                && (request.WardId == null || ward.Id == request.WardId)
            join patient in dbContext.Patients.AsNoTracking() on admission.PatientId equals patient.Id
            join room in dbContext.Rooms.AsNoTracking() on admission.RoomId equals room.Id
            join bed in dbContext.Beds.AsNoTracking() on admission.BedId equals bed.Id
            select new
            {
                AdmissionId = admission.Id,
                PatientId = patient.Id,
                patient.Name.FirstName,
                patient.Name.LastName,
                patient.Mrn,
                patient.DateOfBirth,
                WardName = ward.NameEn,
                ward.CareLevel,
                RoomCode = room.Code,
                BedCode = bed.Code,
                admission.AdmittedAt,
                admission.AdmittingDiagnosisText,
                admission.ResponsibleProviderId,
            })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return Result.Success<IReadOnlyList<IcuBoardItemDto>>([]);

        var patientIds = rows.Select(row => row.PatientId).Distinct().ToList();
        var now = dateTimeProvider.UtcNow;

        // Materialised then grouped in memory: DateTimeOffset ordering is untranslatable on the
        // SQLite test provider, and an ICU census is small by definition.
        var vitals = await dbContext.VitalSigns.AsNoTracking()
            .Where(v => patientIds.Contains(v.PatientId) && v.EnteredInErrorAt == null)
            .ToListAsync(cancellationToken);

        var latestVitalsByPatient = vitals
            .GroupBy(v => v.PatientId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(v => v.RecordedAt).First());

        var earlyWarningBands = await dbContext.EarlyWarningBands.AsNoTracking()
            .Where(b => b.IsActive)
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var intakeOutput = await dbContext.IntakeOutputRecords.AsNoTracking()
            .Where(record => patientIds.Contains(record.PatientId))
            .Select(record => new { record.PatientId, record.Type, record.AmountMl, record.RecordedAt })
            .ToListAsync(cancellationToken);

        var todaysBalance = intakeOutput
            .Where(record => DateOnly.FromDateTime(record.RecordedAt.UtcDateTime) == today)
            .GroupBy(record => record.PatientId)
            .ToDictionary(
                group => group.Key,
                group => (
                    Intake: group.Where(r => r.Type == IntakeOutputType.Intake).Sum(r => r.AmountMl),
                    Output: group.Where(r => r.Type == IntakeOutputType.Output).Sum(r => r.AmountMl)));

        var devices = await dbContext.PatientDevices.AsNoTracking()
            .Where(device => patientIds.Contains(device.PatientId) && device.RemovedOn == null)
            .Select(device => new { device.PatientId, device.DeviceTypeName })
            .ToListAsync(cancellationToken);

        var devicesByPatient = devices
            .GroupBy(device => device.PatientId)
            .ToDictionary(group => group.Key, group => group.Select(device => device.DeviceTypeName).Distinct().ToList());

        var assessments = await dbContext.Assessments.AsNoTracking()
            .Where(assessment => patientIds.Contains(assessment.PatientId) && assessment.EnteredInErrorAt == null)
            .Select(assessment => new { assessment.PatientId, assessment.AssessmentType, assessment.Score, assessment.Interpretation, assessment.AssessedAt })
            .ToListAsync(cancellationToken);

        // The latest reading of each instrument, newest instruments first, capped for density.
        var scoresByPatient = assessments
            .GroupBy(assessment => assessment.PatientId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .GroupBy(assessment => assessment.AssessmentType)
                    .Select(instrument => instrument.OrderByDescending(a => a.AssessedAt).First())
                    .OrderByDescending(assessment => assessment.AssessedAt)
                    .Take(4)
                    .Select(assessment => new IcuScoreDto(
                        assessment.AssessmentType, assessment.Score, assessment.Interpretation, assessment.AssessedAt))
                    .ToList());

        var infusions = await dbContext.MedicationOrders.AsNoTracking()
            .Where(order => patientIds.Contains(order.PatientId)
                && order.Status == MedicationOrderStatus.Active
                && order.Route == MedicationRoute.IV)
            .Select(order => order.PatientId)
            .ToListAsync(cancellationToken);

        var infusionCounts = infusions.GroupBy(id => id).ToDictionary(group => group.Key, group => group.Count());

        var criticalResults = await dbContext.LaboratoryResults.AsNoTracking()
            .Where(result => patientIds.Contains(result.PatientId) && result.CriticalFlag && result.CriticalAcknowledgedAt == null)
            .Select(result => result.PatientId)
            .ToListAsync(cancellationToken);

        var criticalCounts = criticalResults.GroupBy(id => id).ToDictionary(group => group.Key, group => group.Count());

        var alerts = await dbContext.ClinicalAlerts.AsNoTracking()
            .Where(alert => patientIds.Contains(alert.PatientId) && alert.Status == ClinicalAlertStatus.Active)
            .Select(alert => alert.PatientId)
            .ToListAsync(cancellationToken);

        var alertCounts = alerts.GroupBy(id => id).ToDictionary(group => group.Key, group => group.Count());

        var providerIds = rows.Select(row => row.ResponsibleProviderId).Distinct().ToList();
        var providerNames = await dbContext.AppUsers.AsNoTracking()
            .Where(user => providerIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => $"{user.Name.FirstName} {user.Name.LastName}".Trim(), cancellationToken);

        var items = rows
            .Select(row =>
            {
                var latest = latestVitalsByPatient.GetValueOrDefault(row.PatientId);
                var balance = todaysBalance.GetValueOrDefault(row.PatientId);

                return new IcuBoardItemDto(
                    row.AdmissionId,
                    row.PatientId,
                    row.FirstName,
                    row.LastName,
                    row.Mrn,
                    row.DateOfBirth,
                    row.WardName,
                    row.CareLevel.ToString(),
                    row.RoomCode,
                    row.BedCode,
                    row.AdmittedAt,
                    row.AdmittingDiagnosisText,
                    row.ResponsibleProviderId,
                    providerNames.GetValueOrDefault(row.ResponsibleProviderId),
                    latest is null
                        ? null
                        : new IcuVitalsDto(
                            latest.RecordedAt, latest.TemperatureCelsius, latest.SystolicBloodPressure,
                            latest.DiastolicBloodPressure, latest.HeartRate, latest.RespiratoryRate,
                            latest.OxygenSaturation, latest.ConsciousnessScore),
                    latest is null ? null : (int)Math.Max(0, (now - latest.RecordedAt).TotalMinutes),
                    latest is null || earlyWarningBands.Count == 0
                        ? null
                        : Vitals.EarlyWarningCalculator.Compute(latest, earlyWarningBands).Total,
                    balance.Intake,
                    balance.Output,
                    devicesByPatient.GetValueOrDefault(row.PatientId) ?? [],
                    scoresByPatient.GetValueOrDefault(row.PatientId) ?? [],
                    infusionCounts.GetValueOrDefault(row.PatientId),
                    criticalCounts.GetValueOrDefault(row.PatientId),
                    alertCounts.GetValueOrDefault(row.PatientId));
            })
            // The stalest observations lead -- that is who the round goes to see first.
            .OrderByDescending(item => item.MinutesSinceVitals ?? int.MaxValue)
            .ToList();

        return Result.Success<IReadOnlyList<IcuBoardItemDto>>(items);
    }
}
