using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.DischargeSummaries.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.DischargeSummaries.Queries.GetDraftDischargeSummaryWorklist;

/// <summary>
/// Cross-patient worklist of discharge summaries left in draft (Master EMR Spec §58). A patient
/// who has physically left without a finalised summary is the case this list exists to surface,
/// so the oldest draft leads. Ordered in memory: DateTimeOffset ordering does not translate on the
/// SQLite test provider.
/// </summary>
public sealed class GetDraftDischargeSummaryWorklistQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetDraftDischargeSummaryWorklistQuery, Result<IReadOnlyList<DraftDischargeSummaryWorklistItemDto>>>
{
    public async Task<Result<IReadOnlyList<DraftDischargeSummaryWorklistItemDto>>> Handle(
        GetDraftDischargeSummaryWorklistQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.DischargeSummaries.AsNoTracking()
            .Where(summary => summary.Status == DischargeSummaryStatus.Draft)
            .Join(
                dbContext.Patients.AsNoTracking(),
                summary => summary.PatientId,
                patient => patient.Id,
                (summary, patient) => new DraftDischargeSummaryWorklistItemDto(
                    summary.Id,
                    patient.Id,
                    patient.Name.FirstName,
                    patient.Name.LastName,
                    patient.Mrn,
                    summary.FinalDiagnosisText,
                    summary.PreparedBy,
                    null,
                    summary.PreparedAt))
            .ToListAsync(cancellationToken);

        var preparerIds = items.Select(item => item.PreparedBy).Distinct().ToList();

        var preparerNames = await dbContext.AppUsers.AsNoTracking()
            .Where(user => preparerIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => $"{user.Name.FirstName} {user.Name.LastName}".Trim(), cancellationToken);

        return Result.Success<IReadOnlyList<DraftDischargeSummaryWorklistItemDto>>(
            items
                .Select(item => item with { PreparedByName = preparerNames.GetValueOrDefault(item.PreparedBy) })
                .OrderBy(item => item.PreparedAt)
                .ToList());
    }
}
