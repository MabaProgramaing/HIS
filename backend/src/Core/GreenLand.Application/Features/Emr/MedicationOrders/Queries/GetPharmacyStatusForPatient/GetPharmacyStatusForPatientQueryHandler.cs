using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Queries.GetPharmacyStatusForPatient;

/// <summary>
/// Reads the pharmacy's view of this patient's prescriptions. A projection only -- it writes
/// nothing and owns nothing, which is why it can live on the EMR side without pharmacy losing
/// ownership of the record it is describing.
/// </summary>
public sealed class GetPharmacyStatusForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPharmacyStatusForPatientQuery, Result<IReadOnlyList<MedicationOrderPharmacyStatusDto>>>
{
    public async Task<Result<IReadOnlyList<MedicationOrderPharmacyStatusDto>>> Handle(
        GetPharmacyStatusForPatientQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(order => order.PatientId == request.PatientId)
            .Select(order => new
            {
                order.Id,
                order.MedicationOrderId,
                order.Status,
                order.OrderVersion,
                order.DispensedQuantity,
                order.RequestedQuantity,
                order.ReceivedAt,
                LocationName = dbContext.PharmacyLocations
                    .Where(location => location.Id == order.PharmacyLocationId)
                    .Select(location => location.NameEn)
                    .FirstOrDefault(),
                IsVerified = dbContext.PharmacyVerifications.Any(verification =>
                    verification.PharmacyOrderId == order.Id
                    && verification.OrderVersion == order.OrderVersion
                    && (verification.Outcome == VerificationOutcome.Verified
                        || verification.Outcome == VerificationOutcome.VerifiedWithIntervention)),
                OpenClarifications = dbContext.PrescriberClarifications.Count(clarification =>
                    clarification.PharmacyOrderId == order.Id && clarification.Status == ClarificationStatus.Open),
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row => new MedicationOrderPharmacyStatusDto(
                row.MedicationOrderId,
                row.Status.ToString(),
                row.IsVerified,
                row.OpenClarifications,
                row.DispensedQuantity,
                row.RequestedQuantity,
                row.RequestedQuantity is { } requested ? Math.Max(0m, requested - row.DispensedQuantity) : null,
                row.LocationName,
                row.ReceivedAt))
            .ToList();

        return Result.Success<IReadOnlyList<MedicationOrderPharmacyStatusDto>>(items);
    }
}
