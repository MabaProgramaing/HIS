using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Queries.GetPharmacyStatusForPatient;

/// <summary>
/// What the pharmacy has done with this patient's prescriptions, for display on the chart.
///
/// Prescribing already reaches the pharmacy -- the domain event creates the pharmacy order -- but
/// nothing came back, so a prescriber had no way to see whether their order had been verified,
/// queried or dispensed without phoning. This is the return leg, and it is strictly a read: the EMR
/// never writes a pharmacy record, and pharmacy remains the owner of every status on it (spec §41).
/// </summary>
public sealed record GetPharmacyStatusForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<MedicationOrderPharmacyStatusDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:medication-orders:read";
}

/// <summary>
/// One prescription's pharmacy state, keyed by the medication order the prescriber wrote so the
/// chart can line it up without knowing anything about pharmacy's own identifiers.
/// </summary>
public sealed record MedicationOrderPharmacyStatusDto(
    Guid MedicationOrderId,
    string Status,
    bool IsVerifiedForCurrentVersion,
    int OpenClarificationCount,
    decimal DispensedQuantity,
    decimal? RequestedQuantity,
    decimal? RemainingQuantity,
    string? PharmacyLocationName,
    DateTimeOffset ReceivedAt);
