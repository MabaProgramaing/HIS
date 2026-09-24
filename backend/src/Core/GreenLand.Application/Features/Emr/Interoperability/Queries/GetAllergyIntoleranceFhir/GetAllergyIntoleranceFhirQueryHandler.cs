using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Interoperability.Queries.GetAllergyIntoleranceFhir;

/// <summary>
/// Maps an Allergy to a FHIR R4 AllergyIntolerance resource (spec §74). `code` is text-only
/// (`Allergen` is a free-text string, not a ClinicalCode) -- an honest reflection of what this
/// system actually captures, not a fabricated code. See PHASE_18_INTEROPERABILITY_BLUEPRINT.md §1
/// for why Allergy wasn't retrofitted onto ClinicalCode as part of this phase.
/// </summary>
public sealed class GetAllergyIntoleranceFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetAllergyIntoleranceFhirQuery, Result<FhirAllergyIntolerance>>
{
    private const string ClinicalSystem = "http://terminology.hl7.org/CodeSystem/allergyintolerance-clinical";
    private const string VerificationSystem = "http://terminology.hl7.org/CodeSystem/allergyintolerance-verification";

    public async Task<Result<FhirAllergyIntolerance>> Handle(GetAllergyIntoleranceFhirQuery request, CancellationToken cancellationToken)
    {
        var allergy = await dbContext.Allergies
            .AsNoTracking()
            .Where(a => a.Id == request.Id)
            .Select(a => new
            {
                a.Id,
                a.PatientId,
                a.Category,
                a.Allergen,
                a.ReactionDescription,
                a.Severity,
                a.Criticality,
                a.VerificationStatus,
                a.Status,
                a.OnsetDate,
                ConfidentialityLevel = dbContext.Patients
                    .Where(p => p.Id == a.PatientId)
                    .Select(p => p.ConfidentialityLevel)
                    .FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (allergy is null)
            return Result.Failure<FhirAllergyIntolerance>(Error.NotFound("Allergy.NotFound", $"Allergy '{request.Id}' was not found."));

        var category = ToFhirCategory(allergy.Category);

        var resource = new FhirAllergyIntolerance(
            "AllergyIntolerance",
            allergy.Id.ToString(),
            new FhirCodeableConcept([new FhirCoding(ClinicalSystem, ToFhirClinicalStatus(allergy.Status), allergy.Status.ToString())], null),
            new FhirCodeableConcept([new FhirCoding(VerificationSystem, ToFhirVerificationStatus(allergy.VerificationStatus), allergy.VerificationStatus.ToString())], null),
            category is null ? [] : [category],
            ToFhirCriticality(allergy.Criticality),
            new FhirCodeableConcept(null, allergy.Allergen),
            new FhirReference($"Patient/{allergy.PatientId}"),
            allergy.OnsetDate?.ToString("yyyy-MM-dd"),
            [new FhirAllergyReaction(allergy.ReactionDescription, ToFhirSeverity(allergy.Severity))]);

        // Gated since HIS-187, through the same call that records the export: a confidential patient is
        // refused here exactly as they are at the internal door, and the refusal is audited against
        // this door by name. The resource above is built and discarded on a refusal -- nothing is
        // disclosed, and the alternative (checking before mapping) would put the decision in a
        // different place in each handler.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, allergy.PatientId, allergy.ConfidentialityLevel,
            nameof(Allergy), allergy.Id, "AllergyIntolerance", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirAllergyIntolerance>(denied);
        }

        return Result.Success(resource);
    }

    private static string ToFhirClinicalStatus(AllergyStatus status) => status switch
    {
        AllergyStatus.Active => "active",
        AllergyStatus.Inactive => "inactive",
        AllergyStatus.Resolved => "resolved",
        _ => "active",
    };

    private static string ToFhirVerificationStatus(AllergyVerificationStatus status) => status switch
    {
        AllergyVerificationStatus.Unconfirmed => "unconfirmed",
        AllergyVerificationStatus.Confirmed => "confirmed",
        AllergyVerificationStatus.Refuted => "refuted",
        AllergyVerificationStatus.EnteredInError => "entered-in-error",
        _ => "unconfirmed",
    };

    private static string? ToFhirCategory(AllergyCategory category) => category switch
    {
        AllergyCategory.Medication => "medication",
        AllergyCategory.Food => "food",
        AllergyCategory.Environmental => "environment",
        AllergyCategory.Contrast => "medication",
        _ => null,
    };

    private static string ToFhirCriticality(AllergyCriticality criticality) => criticality switch
    {
        AllergyCriticality.Low => "low",
        AllergyCriticality.High => "high",
        AllergyCriticality.UnableToAssess => "unable-to-assess",
        _ => "unable-to-assess",
    };

    private static string ToFhirSeverity(AllergySeverity severity) => severity switch
    {
        AllergySeverity.Mild => "mild",
        AllergySeverity.Moderate => "moderate",
        AllergySeverity.Severe => "severe",
        AllergySeverity.LifeThreatening => "severe",
        _ => "moderate",
    };
}
