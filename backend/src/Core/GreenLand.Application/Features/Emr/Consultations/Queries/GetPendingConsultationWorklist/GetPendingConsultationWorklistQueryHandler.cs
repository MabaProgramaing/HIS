using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Consultations.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Consultations.Queries.GetPendingConsultationWorklist;

/// <summary>
/// Cross-patient consultation worklist: requests that have been raised or accepted but not yet
/// answered (Master EMR Spec §58). Oldest first, so the longest-waiting clinical question leads.
/// Ordered in memory: DateTimeOffset ordering does not translate on the SQLite test provider.
/// </summary>
public sealed class GetPendingConsultationWorklistQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPendingConsultationWorklistQuery, Result<IReadOnlyList<PendingConsultationWorklistItemDto>>>
{
    public async Task<Result<IReadOnlyList<PendingConsultationWorklistItemDto>>> Handle(
        GetPendingConsultationWorklistQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.Consultations.AsNoTracking()
            .Where(consultation =>
                consultation.Status == ConsultationStatus.Requested || consultation.Status == ConsultationStatus.Accepted)
            .Join(
                dbContext.Patients.AsNoTracking(),
                consultation => consultation.PatientId,
                patient => patient.Id,
                (consultation, patient) => new PendingConsultationWorklistItemDto(
                    consultation.Id,
                    patient.Id,
                    patient.Name.FirstName,
                    patient.Name.LastName,
                    patient.Mrn,
                    consultation.RequestedSpecialty,
                    consultation.ClinicalQuestion,
                    consultation.Priority.ToString(),
                    consultation.Status.ToString(),
                    consultation.RequestingProviderId,
                    null,
                    consultation.RequestedAt))
            .ToListAsync(cancellationToken);

        var providerIds = items.Select(item => item.RequestingProviderId).Distinct().ToList();

        var providerNames = await dbContext.AppUsers.AsNoTracking()
            .Where(user => providerIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => $"{user.Name.FirstName} {user.Name.LastName}".Trim(), cancellationToken);

        return Result.Success<IReadOnlyList<PendingConsultationWorklistItemDto>>(
            items
                .Select(item => item with { RequestingProviderName = providerNames.GetValueOrDefault(item.RequestingProviderId) })
                .OrderBy(item => item.RequestedAt)
                .ToList());
    }
}
