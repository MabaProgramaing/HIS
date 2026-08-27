using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalOrders.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Queries.ListClinicalOrdersForPatient;

/// <summary>
/// Orders/filters at the DB level by OrderedAt (DateTimeOffset) -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap").
/// </summary>
public sealed class ListClinicalOrdersForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListClinicalOrdersForPatientQuery, Result<CursorPagedResult<ClinicalOrderDto>>>
{
    public async Task<Result<CursorPagedResult<ClinicalOrderDto>>> Handle(ListClinicalOrdersForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ClinicalOrders.AsNoTracking().Where(o => o.PatientId == request.PatientId);

        if (request.OrderType is not null)
            query = query.Where(o => o.OrderType == request.OrderType);

        if (request.Status is not null)
            query = query.Where(o => o.Status == request.Status);

        if (request.AfterId is not null)
        {
            var afterOrder = await dbContext.ClinicalOrders.AsNoTracking()
                .Where(o => o.Id == request.AfterId)
                .Select(o => new { o.OrderedAt, o.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterOrder is not null)
            {
                query = query.Where(o => o.OrderedAt < afterOrder.OrderedAt
                    || (o.OrderedAt == afterOrder.OrderedAt && o.Id.CompareTo(afterOrder.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var orders = await query
            .OrderByDescending(o => o.OrderedAt).ThenBy(o => o.Id)
            .Take(pageSize + 1)
            .Select(o => new ClinicalOrderDto(
                o.Id, o.PatientId, o.EncounterId, o.OrderType.ToString(), o.Priority.ToString(), o.OrderingProviderId,
                o.OrderedAt, o.RequestedAt, o.ClinicalIndication, o.Instructions, o.Status.ToString(), o.CancellationReason, o.RelatedDiagnosisId,
                o.LabTestDefinitionId, o.RadiologyStudyDefinitionId, o.ProcedureDefinitionId, o.OrderableName))
            .ToListAsync(cancellationToken);

        var hasMore = orders.Count > pageSize;
        var pageItems = hasMore ? orders.Take(pageSize).ToList() : orders;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ClinicalOrderDto>(pageItems, nextCursor));
    }
}
