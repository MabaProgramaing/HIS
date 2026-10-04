using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.MedicationAdministrations.DTOs;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicationAdministrations.Queries;

/// <summary>
/// The MAR with pharmacy fulfilment joined in (spec §86). A nurse standing at the bedside needs to
/// know whether the dose she is about to record was ever actually dispensed -- a MAR that cannot
/// answer that invites administering from ward stock that pharmacy never verified.
/// </summary>
public sealed class ListMedicationAdministrationsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListMedicationAdministrationsForPatientQuery, Result<IReadOnlyList<MedicationAdministrationDto>>>
{
    public async Task<Result<IReadOnlyList<MedicationAdministrationDto>>> Handle(
        ListMedicationAdministrationsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.MedicationAdministrations.AsNoTracking().Where(a => a.PatientId == request.PatientId);

        if (request.Status is not null)
            query = query.Where(a => a.Status == request.Status);

        var administrations = await query
            .Select(a => new
            {
                a.Id, a.PatientId, a.MedicationOrderId, a.MedicationName, a.Dose, a.Route,
                a.ScheduledAt, a.AdministeredAt, a.AdministeredBy, a.Status,
                a.NotGivenReasonItemId, a.NotGivenReason, a.Notes, a.CorrectsAdministrationId,
            })
            .ToListAsync(cancellationToken);

        var orderIds = administrations.Select(a => a.MedicationOrderId).Distinct().ToList();

        var pharmacyByOrder = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(p => orderIds.Contains(p.MedicationOrderId))
            .Select(p => new { p.Id, p.MedicationOrderId, p.Status })
            .ToDictionaryAsync(p => p.MedicationOrderId, cancellationToken);

        var pharmacyOrderIds = pharmacyByOrder.Values.Select(p => p.Id).ToList();

        // Quantity actually out of the pharmacy: finalized/partial dispenses only, keyed back to the
        // clinical order through the pharmacy queue entry.
        var dispensedByPharmacyOrder = await (
            from dispense in dbContext.Dispenses.AsNoTracking()
            where pharmacyOrderIds.Contains(dispense.PharmacyOrderId)
                && (dispense.Status == DispenseStatus.Finalized || dispense.Status == DispenseStatus.PartiallyFinalized)
            join line in dbContext.DispenseLines.AsNoTracking() on dispense.Id equals line.DispenseId
            group line.Quantity by dispense.PharmacyOrderId into grouped
            select new { PharmacyOrderId = grouped.Key, Quantity = grouped.Sum() })
            .ToDictionaryAsync(g => g.PharmacyOrderId, g => g.Quantity, cancellationToken);

        // Ordered in memory: DateTimeOffset ORDER BY is not translatable on the SQLite test provider.
        var dtos = administrations
            .OrderByDescending(a => a.ScheduledAt)
            .Select(a =>
            {
                var pharmacy = pharmacyByOrder.GetValueOrDefault(a.MedicationOrderId);
                decimal? dispensed = pharmacy is not null
                    ? dispensedByPharmacyOrder.GetValueOrDefault(pharmacy.Id)
                    : null;

                return new MedicationAdministrationDto(
                    a.Id, a.PatientId, a.MedicationOrderId, a.MedicationName, a.Dose, a.Route,
                    a.ScheduledAt, a.AdministeredAt, a.AdministeredBy, a.Status.ToString(),
                    a.NotGivenReasonItemId, a.NotGivenReason, a.Notes,
                    pharmacy?.Status.ToString(),
                    dispensed is > 0 ? dispensed : null,
                    dispensed is > 0,
                    a.CorrectsAdministrationId);
            })
            .ToList();

        return Result.Success<IReadOnlyList<MedicationAdministrationDto>>(dtos);
    }
}
