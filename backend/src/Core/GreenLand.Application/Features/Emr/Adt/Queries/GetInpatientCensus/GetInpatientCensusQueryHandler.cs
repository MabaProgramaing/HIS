using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Adt.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Adt.Queries.GetInpatientCensus;

/// <summary>
/// The ward board (Master EMR Spec §45): every currently occupied bed with the patient, their
/// length of stay, the responsible physician, and the safety counts that decide who gets seen
/// first. Counts are aggregated per page of admissions rather than per row, so a full-house census
/// is a fixed number of queries.
/// </summary>
public sealed class GetInpatientCensusQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetInpatientCensusQuery, Result<IReadOnlyList<InpatientCensusItemDto>>>
{
    public async Task<Result<IReadOnlyList<InpatientCensusItemDto>>> Handle(
        GetInpatientCensusQuery request, CancellationToken cancellationToken)
    {
        var admissionsQuery = dbContext.Admissions.AsNoTracking().Where(a => a.Status == AdmissionStatus.Active);

        if (request.WardId is not null)
            admissionsQuery = admissionsQuery.Where(a => a.WardId == request.WardId);

        var rows = await (
            from admission in admissionsQuery
            join patient in dbContext.Patients.AsNoTracking() on admission.PatientId equals patient.Id
            join ward in dbContext.Wards.AsNoTracking() on admission.WardId equals ward.Id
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
                patient.BiologicalSex,
                patient.IsVip,
                WardId = ward.Id,
                WardName = ward.NameEn,
                RoomCode = room.Code,
                BedCode = bed.Code,
                admission.AdmissionType,
                admission.AdmittingDiagnosisText,
                admission.AdmittedAt,
                admission.PlannedDischargeAt,
                admission.ResponsibleProviderId,
            })
            .ToListAsync(cancellationToken);

        var patientIds = rows.Select(row => row.PatientId).Distinct().ToList();
        var providerIds = rows.Select(row => row.ResponsibleProviderId).Distinct().ToList();

        var providerNames = await dbContext.AppUsers.AsNoTracking()
            .Where(user => providerIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => $"{user.Name.FirstName} {user.Name.LastName}".Trim(), cancellationToken);

        var alerts = await dbContext.ClinicalAlerts.AsNoTracking()
            .Where(alert => patientIds.Contains(alert.PatientId) && alert.Status == ClinicalAlertStatus.Active)
            .Select(alert => new { alert.PatientId, alert.Severity })
            .ToListAsync(cancellationToken);

        var criticalResults = await dbContext.LaboratoryResults.AsNoTracking()
            .Where(result => patientIds.Contains(result.PatientId) && result.CriticalFlag && result.CriticalAcknowledgedAt == null)
            .Select(result => result.PatientId)
            .ToListAsync(cancellationToken);

        var allergies = await dbContext.Allergies.AsNoTracking()
            .Where(allergy => patientIds.Contains(allergy.PatientId) && allergy.Status == AllergyStatus.Active)
            .Select(allergy => allergy.PatientId)
            .ToListAsync(cancellationToken);

        var alertsByPatient = alerts.GroupBy(alert => alert.PatientId).ToDictionary(group => group.Key, group => group.ToList());
        var criticalResultsByPatient = criticalResults.GroupBy(id => id).ToDictionary(group => group.Key, group => group.Count());
        var allergiesByPatient = allergies.GroupBy(id => id).ToDictionary(group => group.Key, group => group.Count());

        var items = rows
            .Select(row =>
            {
                var patientAlerts = alertsByPatient.GetValueOrDefault(row.PatientId) ?? [];

                return new InpatientCensusItemDto(
                    row.AdmissionId,
                    row.PatientId,
                    row.FirstName,
                    row.LastName,
                    row.Mrn,
                    row.DateOfBirth,
                    row.BiologicalSex.ToString(),
                    row.WardId,
                    row.WardName,
                    row.RoomCode,
                    row.BedCode,
                    row.AdmissionType.ToString(),
                    row.AdmittingDiagnosisText,
                    row.AdmittedAt,
                    row.PlannedDischargeAt,
                    row.ResponsibleProviderId,
                    providerNames.GetValueOrDefault(row.ResponsibleProviderId),
                    patientAlerts.Count,
                    patientAlerts.Count(alert => alert.Severity == ClinicalAlertSeverity.Critical),
                    criticalResultsByPatient.GetValueOrDefault(row.PatientId),
                    allergiesByPatient.GetValueOrDefault(row.PatientId),
                    row.IsVip);
            })
            .OrderBy(item => item.WardName)
            .ThenBy(item => item.RoomCode)
            .ThenBy(item => item.BedCode)
            .ToList();

        return Result.Success<IReadOnlyList<InpatientCensusItemDto>>(items);
    }
}
