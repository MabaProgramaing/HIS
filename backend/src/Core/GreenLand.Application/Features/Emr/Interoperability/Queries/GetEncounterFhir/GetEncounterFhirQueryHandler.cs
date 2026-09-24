using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Interoperability.Queries.GetEncounterFhir;

/// <summary>
/// Maps the internal Encounter aggregate to a FHIR R4 Encounter resource (spec §74). `class` uses
/// the standard HL7 v3-ActCode system, since EncounterType has no direct FHIR equivalent field.
/// </summary>
public sealed class GetEncounterFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetEncounterFhirQuery, Result<FhirEncounter>>
{
    private const string ActCodeSystem = "http://terminology.hl7.org/CodeSystem/v3-ActCode";

    public async Task<Result<FhirEncounter>> Handle(GetEncounterFhirQuery request, CancellationToken cancellationToken)
    {
        var encounter = await dbContext.Encounters
            .AsNoTracking()
            .Where(e => e.Id == request.Id)
            .Select(e => new
            {
                e.Id,
                e.PatientId,
                e.EncounterType,
                e.Status,
                e.Reason,
                e.StartedAt,
                e.EndedAt,
                e.Facility,
                ConfidentialityLevel = dbContext.Patients
                    .Where(p => p.Id == e.PatientId)
                    .Select(p => p.ConfidentialityLevel)
                    .FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (encounter is null)
            return Result.Failure<FhirEncounter>(Error.NotFound("Encounter.NotFound", $"Encounter '{request.Id}' was not found."));

        var resource = new FhirEncounter(
            "Encounter",
            encounter.Id.ToString(),
            ToFhirStatus(encounter.Status),
            ToFhirClass(encounter.EncounterType),
            new FhirReference($"Patient/{encounter.PatientId}"),
            new FhirPeriod(encounter.StartedAt.ToString("O"), encounter.EndedAt?.ToString("O")),
            [new FhirCodeableConcept(null, encounter.Reason)],
            new FhirReference($"Organization/{Uri.EscapeDataString(encounter.Facility)}", encounter.Facility));

        // Gated since HIS-187, through the same call that records the export: a confidential patient is
        // refused here exactly as they are at the internal door, and the refusal is audited against
        // this door by name. The resource above is built and discarded on a refusal -- nothing is
        // disclosed, and the alternative (checking before mapping) would put the decision in a
        // different place in each handler.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, encounter.PatientId, encounter.ConfidentialityLevel,
            nameof(Encounter), encounter.Id, "Encounter", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirEncounter>(denied);
        }

        return Result.Success(resource);
    }

    private static string ToFhirStatus(EncounterStatus status) => status switch
    {
        EncounterStatus.Planned => "planned",
        EncounterStatus.InProgress => "in-progress",
        EncounterStatus.Completed => "finished",
        EncounterStatus.Cancelled => "cancelled",
        _ => "unknown",
    };

    private static FhirCoding ToFhirClass(EncounterType type) => type switch
    {
        EncounterType.Outpatient => new FhirCoding(ActCodeSystem, "AMB", "ambulatory"),
        EncounterType.Emergency => new FhirCoding(ActCodeSystem, "EMER", "emergency"),
        EncounterType.Inpatient => new FhirCoding(ActCodeSystem, "IMP", "inpatient encounter"),
        EncounterType.Observation => new FhirCoding(ActCodeSystem, "OBSENC", "observation encounter"),
        EncounterType.DaySurgery => new FhirCoding(ActCodeSystem, "SS", "short stay"),
        EncounterType.Telemedicine => new FhirCoding(ActCodeSystem, "VR", "virtual"),
        EncounterType.HomeCare => new FhirCoding(ActCodeSystem, "HH", "home health"),
        _ => new FhirCoding(ActCodeSystem, "AMB", "ambulatory"),
    };
}
