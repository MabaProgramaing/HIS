using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.MedicationOrders.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Queries.ListMedicationOrdersForPatient;

/// <summary>
/// Orders/filters at the DB level by CreatedAt (DateTimeOffset) -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap").
/// </summary>
public sealed class ListMedicationOrdersForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListMedicationOrdersForPatientQuery, Result<CursorPagedResult<MedicationOrderDto>>>
{
    public async Task<Result<CursorPagedResult<MedicationOrderDto>>> Handle(ListMedicationOrdersForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.MedicationOrders.AsNoTracking().Where(m => m.PatientId == request.PatientId);

        if (request.Status is not null)
            query = query.Where(m => m.Status == request.Status);

        if (request.AfterId is not null)
        {
            var afterOrder = await dbContext.MedicationOrders.AsNoTracking()
                .Where(m => m.Id == request.AfterId)
                .Select(m => new { m.CreatedAt, m.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterOrder is not null)
            {
                query = query.Where(m => m.CreatedAt < afterOrder.CreatedAt
                    || (m.CreatedAt == afterOrder.CreatedAt && m.Id.CompareTo(afterOrder.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var orders = await query
            .OrderByDescending(m => m.CreatedAt).ThenBy(m => m.Id)
            .Take(pageSize + 1)
            .Select(m => new MedicationOrderDto(
                m.Id, m.PatientId, m.EncounterId, m.MedicationName, m.GenericName, m.Brand, m.Strength, m.Dose, m.Route.ToString(),
                m.Frequency, m.Duration, m.Timing, m.StartDate, m.EndDate, m.Indication, m.PrescriberId, null, m.Status.ToString(),
                m.Source.ToString(), m.Instructions, m.DiscontinuationReason))
            .ToListAsync(cancellationToken);

        var hasMore = orders.Count > pageSize;
        var pageItems = hasMore ? orders.Take(pageSize).ToList() : orders;

        // The medication list names its prescriber (spec §19); resolved per page rather than joined
        // so the projection above stays a single translatable Select.
        var prescriberIds = pageItems.Select(o => o.PrescriberId).Distinct().ToList();

        var prescriberNames = await dbContext.AppUsers.AsNoTracking()
            .Where(u => prescriberIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}".Trim(), cancellationToken);

        var namedItems = pageItems
            .Select(o => o with { PrescriberName = prescriberNames.GetValueOrDefault(o.PrescriberId) })
            .ToList();

        var nextCursor = hasMore ? namedItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<MedicationOrderDto>(namedItems, nextCursor));
    }
}
