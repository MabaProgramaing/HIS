using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Encounters.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Encounters.Queries.ListEncountersForPatient;

public sealed class ListEncountersForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListEncountersForPatientQuery, Result<CursorPagedResult<EncounterDto>>>
{
    public async Task<Result<CursorPagedResult<EncounterDto>>> Handle(ListEncountersForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Encounters.AsNoTracking().Where(e => e.PatientId == request.PatientId);

        if (request.FromDate is not null)
            query = query.Where(e => e.StartedAt >= request.FromDate);

        if (request.ToDate is not null)
            query = query.Where(e => e.StartedAt <= request.ToDate);

        if (request.AfterId is not null)
        {
            var afterEncounter = await dbContext.Encounters.AsNoTracking()
                .Where(e => e.Id == request.AfterId)
                .Select(e => new { e.StartedAt, e.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterEncounter is not null)
            {
                query = query.Where(e => e.StartedAt < afterEncounter.StartedAt
                    || (e.StartedAt == afterEncounter.StartedAt && e.Id.CompareTo(afterEncounter.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var encounters = await query
            .OrderByDescending(e => e.StartedAt).ThenBy(e => e.Id)
            .Take(pageSize + 1)
            .Select(e => new EncounterDto(
                e.Id,
                e.PatientId,
                e.EncounterType.ToString(),
                e.Status.ToString(),
                e.Reason,
                e.ChiefComplaint,
                e.StartedAt,
                e.EndedAt,
                e.Facility,
                e.Department,
                e.FacilityItemId,
                e.DepartmentItemId,
                dbContext.ClinicalCatalogItems.Where(i => i.Id == e.DepartmentItemId).Select(i => i.NameEn).FirstOrDefault(),
                e.ProviderId,
                null,
                e.Location,
                e.Disposition == null ? null : e.Disposition.ToString(),
                e.DispositionNotes,
                e.CreatedAt))
            .ToListAsync(cancellationToken);

        var hasMore = encounters.Count > pageSize;
        var pageItems = hasMore ? encounters.Take(pageSize).ToList() : encounters;

        // Each encounter names its provider (spec §16); resolved per page rather than joined so the
        // projection above stays a single translatable Select.
        var providerIds = pageItems.Where(e => e.ProviderId != null).Select(e => e.ProviderId!.Value).Distinct().ToList();

        var providerNames = providerIds.Count == 0
            ? []
            : await dbContext.AppUsers.AsNoTracking()
                .Where(u => providerIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}".Trim(), cancellationToken);

        pageItems = pageItems
            .Select(e => e.ProviderId is Guid id && providerNames.TryGetValue(id, out var name) ? e with { ProviderName = name } : e)
            .ToList();
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<EncounterDto>(pageItems, nextCursor));
    }
}
