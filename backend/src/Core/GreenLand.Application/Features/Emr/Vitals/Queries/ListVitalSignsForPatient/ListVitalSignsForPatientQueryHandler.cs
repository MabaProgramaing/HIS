using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Vitals.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Vitals.Queries.ListVitalSignsForPatient;

/// <summary>
/// Orders/filters at the DB level by RecordedAt (DateTimeOffset) -- correct for Postgres, but not
/// unit-testable under the SQLite test fixture (see PROGRESS.md "Known Test Infrastructure Gap"),
/// same as ListClinicalNotesForPatientQueryHandler.
/// </summary>
public sealed class ListVitalSignsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListVitalSignsForPatientQuery, Result<CursorPagedResult<VitalSignsDto>>>
{
    public async Task<Result<CursorPagedResult<VitalSignsDto>>> Handle(ListVitalSignsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.VitalSigns.AsNoTracking().Where(v => v.PatientId == request.PatientId);

        if (request.AfterId is not null)
        {
            var afterReading = await dbContext.VitalSigns.AsNoTracking()
                .Where(v => v.Id == request.AfterId)
                .Select(v => new { v.RecordedAt, v.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterReading is not null)
            {
                query = query.Where(v => v.RecordedAt < afterReading.RecordedAt
                    || (v.RecordedAt == afterReading.RecordedAt && v.Id.CompareTo(afterReading.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var readings = await query
            .OrderByDescending(v => v.RecordedAt).ThenBy(v => v.Id)
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);

        var hasMore = readings.Count > pageSize;
        var pageItems = hasMore ? readings.Take(pageSize).ToList() : readings;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        // Vitals name their recorder (spec §19) -- resolved per page, not joined, so the entity
        // read above stays a plain query the DTO mapper can compute BMI and flags from.
        var recorderIds = pageItems.Select(v => v.RecordedBy).Distinct().ToList();

        var recorderNames = await dbContext.AppUsers.AsNoTracking()
            .Where(u => recorderIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}".Trim(), cancellationToken);

        var dtos = pageItems
            .Select(v => VitalSignsDtoMapper.ToDto(v) with { RecordedByName = recorderNames.GetValueOrDefault(v.RecordedBy) })
            .ToList();

        return Result.Success(new CursorPagedResult<VitalSignsDto>(dtos, nextCursor));
    }
}
