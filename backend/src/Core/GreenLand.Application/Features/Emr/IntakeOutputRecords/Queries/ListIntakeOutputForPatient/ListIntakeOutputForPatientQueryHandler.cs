using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.IntakeOutputRecords.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.IntakeOutputRecords.Queries.ListIntakeOutputForPatient;

/// <summary>
/// Orders/filters at the DB level by RecordedAt (DateTimeOffset) -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap").
/// </summary>
public sealed class ListIntakeOutputForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListIntakeOutputForPatientQuery, Result<CursorPagedResult<IntakeOutputRecordDto>>>
{
    public async Task<Result<CursorPagedResult<IntakeOutputRecordDto>>> Handle(ListIntakeOutputForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.IntakeOutputRecords.AsNoTracking().Where(r => r.PatientId == request.PatientId);

        if (request.AfterId is not null)
        {
            var afterRecord = await dbContext.IntakeOutputRecords.AsNoTracking()
                .Where(r => r.Id == request.AfterId)
                .Select(r => new { r.RecordedAt, r.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterRecord is not null)
            {
                query = query.Where(r => r.RecordedAt < afterRecord.RecordedAt
                    || (r.RecordedAt == afterRecord.RecordedAt && r.Id.CompareTo(afterRecord.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var records = await query
            .OrderByDescending(r => r.RecordedAt).ThenBy(r => r.Id)
            .Take(pageSize + 1)
            .Select(r => new IntakeOutputRecordDto(r.Id, r.PatientId, r.EncounterId, r.Type.ToString(), r.Category, r.AmountMl, r.RecordedAt, r.RecordedBy, r.Notes, r.CategoryItemId))
            .ToListAsync(cancellationToken);

        var hasMore = records.Count > pageSize;
        var pageItems = hasMore ? records.Take(pageSize).ToList() : records;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<IntakeOutputRecordDto>(pageItems, nextCursor));
    }
}
