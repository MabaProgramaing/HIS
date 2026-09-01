using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients.Queries.GetPatientChartContext;

/// <summary>
/// Everything the always-visible patient banner needs, in one round trip: the open encounter, the
/// current inpatient admission with its bed location, active allergies, and the outstanding safety
/// counts. The banner renders on every chart screen, so this stays headlines-and-counts only --
/// the owning tabs load the full lists.
/// </summary>
public sealed class GetPatientChartContextQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPatientChartContextQuery, Result<PatientChartContextDto>>
{
    public async Task<Result<PatientChartContextDto>> Handle(GetPatientChartContextQuery request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking()
            .AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<PatientChartContextDto>(
                Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        var openEncounters = await dbContext.Encounters.AsNoTracking()
            .Where(e => e.PatientId == request.PatientId
                && (e.Status == EncounterStatus.InProgress || e.Status == EncounterStatus.Planned))
            .Select(e => new
            {
                e.Id, e.EncounterType, e.Status, e.StartedAt, e.Facility, e.Department, e.Location, e.Reason, e.ProviderId,
                e.DepartmentItemId,
            })
            .ToListAsync(cancellationToken);

        // Ordered in memory: DateTimeOffset ORDER BY is not translatable on the SQLite test provider.
        var encounter = openEncounters
            .OrderByDescending(e => e.Status == EncounterStatus.InProgress)
            .ThenByDescending(e => e.StartedAt)
            .FirstOrDefault();

        var activeAdmissions = await (
            from a in dbContext.Admissions.AsNoTracking()
            where a.PatientId == request.PatientId && a.Status == AdmissionStatus.Active
            join ward in dbContext.Wards.AsNoTracking() on a.WardId equals ward.Id
            join room in dbContext.Rooms.AsNoTracking() on a.RoomId equals room.Id
            join bed in dbContext.Beds.AsNoTracking() on a.BedId equals bed.Id
            select new
            {
                a.Id,
                a.Status,
                a.AdmissionType,
                WardName = ward.NameEn,
                RoomCode = room.Code,
                BedCode = bed.Code,
                a.AdmittedAt,
                a.PlannedDischargeAt,
                a.ResponsibleProviderId,
                a.AdmittingDiagnosisText,
            })
            .ToListAsync(cancellationToken);

        var admission = activeAdmissions.OrderByDescending(a => a.AdmittedAt).FirstOrDefault();

        // The chart tailors itself to the department the encounter belongs to, and keys that off the
        // catalog code rather than the id so the rule stays readable on the client.
        var department = encounter?.DepartmentItemId is Guid departmentItemId
            ? await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => i.Id == departmentItemId)
                .Select(i => new { i.Code, i.NameEn, i.NameAr })
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var providerIds = new List<Guid>();

        if (encounter?.ProviderId is Guid encounterProviderId)
            providerIds.Add(encounterProviderId);

        if (admission is not null)
            providerIds.Add(admission.ResponsibleProviderId);

        var providerNames = providerIds.Count == 0
            ? []
            : await dbContext.AppUsers.AsNoTracking()
                .Where(u => providerIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}".Trim(), cancellationToken);

        var allergies = await dbContext.Allergies.AsNoTracking()
            .Where(a => a.PatientId == request.PatientId && a.Status == AllergyStatus.Active)
            .Select(a => new PatientChartAllergyDto(
                a.Id, a.Allergen, a.Category.ToString(), a.Severity.ToString(), a.Criticality.ToString(),
                a.ReactionDescription))
            .ToListAsync(cancellationToken);

        var activeAlertSeverities = await dbContext.ClinicalAlerts.AsNoTracking()
            .Where(a => a.PatientId == request.PatientId && a.Status == ClinicalAlertStatus.Active)
            .Select(a => a.Severity)
            .ToListAsync(cancellationToken);

        // Isolation precautions and acuity live on the triage assessment, so the banner reads them
        // from the most recent triage for this patient (spec §7).
        var triageAssessments = await dbContext.TriageAssessments.AsNoTracking()
            .Where(t => t.PatientId == request.PatientId)
            .Select(t => new { t.TriagedAt, t.IsolationRequired, t.IsolationReason, t.AcuityLevel })
            .ToListAsync(cancellationToken);

        var latestTriage = triageAssessments.OrderByDescending(t => t.TriagedAt).FirstOrDefault();

        var unacknowledgedCriticalResults = await dbContext.LaboratoryResults.AsNoTracking()
            .CountAsync(
                r => r.PatientId == request.PatientId && r.CriticalFlag && r.CriticalAcknowledgedAt == null,
                cancellationToken);

        return Result.Success(new PatientChartContextDto(
            request.PatientId,
            encounter is null
                ? null
                : new PatientChartEncounterDto(
                    encounter.Id, encounter.EncounterType.ToString(), encounter.Status.ToString(), encounter.StartedAt,
                    encounter.Facility, encounter.Department, encounter.Location, encounter.Reason, encounter.ProviderId,
                    LookupName(providerNames, encounter.ProviderId), encounter.DepartmentItemId,
                    department?.Code, department?.NameEn, department?.NameAr),
            admission is null
                ? null
                : new PatientChartAdmissionDto(
                    admission.Id, admission.Status.ToString(), admission.AdmissionType.ToString(), admission.WardName,
                    admission.RoomCode, admission.BedCode, admission.AdmittedAt, admission.PlannedDischargeAt,
                    admission.ResponsibleProviderId, LookupName(providerNames, admission.ResponsibleProviderId),
                    admission.AdmittingDiagnosisText),
            allergies
                .OrderByDescending(a => a.Criticality == nameof(AllergyCriticality.High))
                .ThenBy(a => a.Allergen)
                .ToList(),
            activeAlertSeverities.Count,
            activeAlertSeverities.Count(severity => severity == ClinicalAlertSeverity.Critical),
            unacknowledgedCriticalResults,
            latestTriage?.IsolationRequired ?? false,
            latestTriage?.IsolationReason,
            latestTriage?.AcuityLevel));
    }

    private static string? LookupName(IReadOnlyDictionary<Guid, string> names, Guid? providerId)
        => providerId is Guid id && names.TryGetValue(id, out var name) ? name : null;
}
