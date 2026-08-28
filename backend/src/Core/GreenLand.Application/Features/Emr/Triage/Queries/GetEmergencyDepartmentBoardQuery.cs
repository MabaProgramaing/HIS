using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Triage.Queries;

/// <summary>
/// The emergency department board (spec §44). Triage already records acuity and isolation, but
/// nobody could see the department as a whole: who is waiting, how long they have been waiting, and
/// where they are. This is that view -- every open emergency encounter with its triage, ordered the
/// way an ED charge nurse reads the room: sickest first, then longest waiting.
/// </summary>
public sealed record GetEmergencyDepartmentBoardQuery : IQuery<Result<IReadOnlyList<EdBoardItemDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:triage:read";
}

/// <summary>One patient in the department. <paramref name="WaitingMinutes"/> is time since arrival, not since triage.</summary>
public sealed record EdBoardItemDto(
    Guid EncounterId,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    DateOnly DateOfBirth,
    string BiologicalSex,
    DateTimeOffset ArrivedAt,
    int WaitingMinutes,
    int? AcuityLevel,
    string? PresentingComplaint,
    int? PainScore,
    bool IsolationRequired,
    string? IsolationReason,
    DateTimeOffset? TriagedAt,
    string? Location,
    string? Disposition,
    int ActiveAlertCount,
    int ActiveAllergyCount,
    int UnacknowledgedCriticalResultCount,
    int OpenOrderCount);

public sealed class GetEmergencyDepartmentBoardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetEmergencyDepartmentBoardQuery, Result<IReadOnlyList<EdBoardItemDto>>>
{
    private static readonly OrderStatus[] OpenOrderStatuses =
    [
        OrderStatus.Draft, OrderStatus.Placed, OrderStatus.Accepted, OrderStatus.Scheduled, OrderStatus.InProgress,
    ];

    public async Task<Result<IReadOnlyList<EdBoardItemDto>>> Handle(
        GetEmergencyDepartmentBoardQuery request, CancellationToken cancellationToken)
    {
        var rows = await (
            from encounter in dbContext.Encounters.AsNoTracking()
            where encounter.EncounterType == EncounterType.Emergency && encounter.Status == EncounterStatus.InProgress
            join patient in dbContext.Patients.AsNoTracking() on encounter.PatientId equals patient.Id
            select new
            {
                EncounterId = encounter.Id,
                PatientId = patient.Id,
                patient.Name.FirstName,
                patient.Name.LastName,
                patient.Mrn,
                patient.DateOfBirth,
                patient.BiologicalSex,
                encounter.StartedAt,
                encounter.Location,
                encounter.Disposition,
            })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return Result.Success<IReadOnlyList<EdBoardItemDto>>([]);

        var encounterIds = rows.Select(row => row.EncounterId).ToList();
        var patientIds = rows.Select(row => row.PatientId).Distinct().ToList();

        // Materialised before ordering: the SQLite test provider cannot translate an ORDER BY over
        // DateTimeOffset, and the ED is never large enough for this to matter.
        var triage = await dbContext.TriageAssessments.AsNoTracking()
            .Where(assessment => encounterIds.Contains(assessment.EncounterId))
            .ToListAsync(cancellationToken);

        var latestTriage = triage
            .GroupBy(assessment => assessment.EncounterId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(assessment => assessment.TriagedAt).First());

        var alerts = await dbContext.ClinicalAlerts.AsNoTracking()
            .Where(alert => patientIds.Contains(alert.PatientId) && alert.Status == ClinicalAlertStatus.Active)
            .Select(alert => alert.PatientId)
            .ToListAsync(cancellationToken);

        var allergies = await dbContext.Allergies.AsNoTracking()
            .Where(allergy => patientIds.Contains(allergy.PatientId) && allergy.Status == AllergyStatus.Active)
            .Select(allergy => allergy.PatientId)
            .ToListAsync(cancellationToken);

        var criticalResults = await dbContext.LaboratoryResults.AsNoTracking()
            .Where(result => patientIds.Contains(result.PatientId) && result.CriticalFlag && result.CriticalAcknowledgedAt == null)
            .Select(result => result.PatientId)
            .ToListAsync(cancellationToken);

        var openOrders = await dbContext.ClinicalOrders.AsNoTracking()
            .Where(order => encounterIds.Contains(order.EncounterId) && OpenOrderStatuses.Contains(order.Status))
            .Select(order => order.EncounterId)
            .ToListAsync(cancellationToken);

        var alertsByPatient = CountBy(alerts);
        var allergiesByPatient = CountBy(allergies);
        var criticalByPatient = CountBy(criticalResults);
        var openOrdersByEncounter = CountBy(openOrders);

        var now = dateTimeProvider.UtcNow;

        var items = rows
            .Select(row =>
            {
                var assessment = latestTriage.GetValueOrDefault(row.EncounterId);

                return new EdBoardItemDto(
                    row.EncounterId,
                    row.PatientId,
                    row.FirstName,
                    row.LastName,
                    row.Mrn,
                    row.DateOfBirth,
                    row.BiologicalSex.ToString(),
                    row.StartedAt,
                    (int)Math.Max(0, (now - row.StartedAt).TotalMinutes),
                    assessment?.AcuityLevel,
                    assessment?.PresentingComplaint,
                    assessment?.PainScore,
                    assessment?.IsolationRequired ?? false,
                    assessment?.IsolationReason,
                    assessment?.TriagedAt,
                    row.Location,
                    row.Disposition?.ToString(),
                    alertsByPatient.GetValueOrDefault(row.PatientId),
                    allergiesByPatient.GetValueOrDefault(row.PatientId),
                    criticalByPatient.GetValueOrDefault(row.PatientId),
                    openOrdersByEncounter.GetValueOrDefault(row.EncounterId));
            })
            // Sickest first; an untriaged patient sorts with acuity 3 so they are neither buried nor
            // pushed above a resuscitation case. Within the same acuity, longest waiting leads.
            .OrderBy(item => item.AcuityLevel ?? 3)
            .ThenByDescending(item => item.WaitingMinutes)
            .ToList();

        return Result.Success<IReadOnlyList<EdBoardItemDto>>(items);
    }

    private static Dictionary<Guid, int> CountBy(List<Guid> ids) =>
        ids.GroupBy(id => id).ToDictionary(group => group.Key, group => group.Count());
}
