using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Interoperability.Queries.GetMedicationRequestFhir;

/// <summary>
/// Maps a MedicationOrder to a FHIR R4 MedicationRequest resource (spec §74).
/// `medicationCodeableConcept` is text-only (MedicationName is free text, not a ClinicalCode) --
/// an honest reflection of what this system captures, not a fabricated RxNorm code. See
/// PHASE_18_INTEROPERABILITY_BLUEPRINT.md §1.
/// </summary>
public sealed class GetMedicationRequestFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetMedicationRequestFhirQuery, Result<FhirMedicationRequest>>
{
    public async Task<Result<FhirMedicationRequest>> Handle(GetMedicationRequestFhirQuery request, CancellationToken cancellationToken)
    {
        var order = await dbContext.MedicationOrders
            .AsNoTracking()
            .Where(m => m.Id == request.Id)
            .Select(m => new
            {
                m.Id,
                m.PatientId,
                m.EncounterId,
                m.MedicationName,
                m.Dose,
                m.Route,
                m.Frequency,
                m.StartDate,
                m.PrescriberId,
                m.Status,
                ConfidentialityLevel = dbContext.Patients
                    .Where(p => p.Id == m.PatientId)
                    .Select(p => p.ConfidentialityLevel)
                    .FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
            return Result.Failure<FhirMedicationRequest>(Error.NotFound("MedicationOrder.NotFound", $"Medication order '{request.Id}' was not found."));

        var resource = new FhirMedicationRequest(
            "MedicationRequest",
            order.Id.ToString(),
            ToFhirStatus(order.Status),
            "order",
            new FhirCodeableConcept(null, order.MedicationName),
            new FhirReference($"Patient/{order.PatientId}"),
            new FhirReference($"Encounter/{order.EncounterId}"),
            order.StartDate.ToString("yyyy-MM-dd"),
            new FhirReference($"Practitioner/{order.PrescriberId}"),
            [new FhirDosage($"{order.Dose} {order.Route} {order.Frequency}", new FhirCodeableConcept(null, order.Route.ToString()))]);

        // Gated since HIS-187, through the same call that records the export: a confidential patient is
        // refused here exactly as they are at the internal door, and the refusal is audited against
        // this door by name. The resource above is built and discarded on a refusal -- nothing is
        // disclosed, and the alternative (checking before mapping) would put the decision in a
        // different place in each handler.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, order.PatientId, order.ConfidentialityLevel,
            nameof(MedicationOrder), order.Id, "MedicationRequest", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirMedicationRequest>(denied);
        }

        return Result.Success(resource);
    }

    private static string ToFhirStatus(MedicationOrderStatus status) => status switch
    {
        MedicationOrderStatus.Active => "active",
        MedicationOrderStatus.Completed => "completed",
        MedicationOrderStatus.Discontinued => "stopped",
        MedicationOrderStatus.OnHold => "on-hold",
        MedicationOrderStatus.Cancelled => "cancelled",
        _ => "unknown",
    };
}
