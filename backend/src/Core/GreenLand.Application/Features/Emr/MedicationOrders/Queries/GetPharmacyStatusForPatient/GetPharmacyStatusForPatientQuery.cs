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
    /// <summary>
    /// The same grant its sibling in this folder demands (HIS-202).
    ///
    /// <para>
    /// <b>This used to be <c>emr:medication-orders:read</c>, which no seed row has ever created</b>, so it
    /// could be granted to nobody -- not even Administrator, which receives every seeded permission -- and
    /// <c>AuthorizationBehavior</c> refused every call to this query for every user.
    /// </para>
    ///
    /// <para>
    /// <b>Why this code rather than a new one.</b> <c>ListMedicationOrdersForPatient</c>, in this same
    /// folder, reading the same patient's medication orders for the same chart, demands
    /// <c>emr:medications:read</c> -- "View patient medication history." This query is the return leg of
    /// that same view: what pharmacy has done with those orders. A caller who cannot list the orders has
    /// nothing to line these statuses up against, so a separate grant would gate nothing while creating a
    /// second permission covering one read.
    /// </para>
    /// </summary>
    public string PermissionCode => "emr:medications:read";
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
