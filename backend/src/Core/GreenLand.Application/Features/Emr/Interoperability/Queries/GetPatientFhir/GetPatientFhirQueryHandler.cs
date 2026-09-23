using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Interoperability.Queries.GetPatientFhir;

/// <summary>
/// Maps the internal Patient aggregate to a FHIR R4 Patient resource (spec §74) -- deliberate
/// adaptation, not a renamed passthrough: MRN/national ID become proper `identifier` entries,
/// BiologicalSex is translated to FHIR's administrative-gender value set rather than exposed
/// as-is. See PHASE_18_INTEROPERABILITY_BLUEPRINT.md.
///
/// <para>
/// <b>Audited since HIS-152</b> — the same event the internal chart read writes, sensitive branch
/// included. See <see cref="FhirChartAccessAudit"/> for why that branch is not repeated here.
/// </para>
/// </summary>
public sealed class GetPatientFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetPatientFhirQuery, Result<FhirPatient>>
{
    public async Task<Result<FhirPatient>> Handle(GetPatientFhirQuery request, CancellationToken cancellationToken)
    {
        var patient = await dbContext.Patients
            .AsNoTracking()
            .Where(p => p.Id == request.Id)
            .Select(p => new
            {
                p.Id,
                p.Mrn,
                p.Name.FirstName,
                p.Name.LastName,
                p.Name.MiddleName,
                p.DateOfBirth,
                p.BiologicalSex,
                p.IsActive,
                p.PhoneNumber,
                p.Email,
                p.AddressLine,
                p.City,
                p.NationalId,
                p.ConfidentialityLevel,
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (patient is null)
            return Result.Failure<FhirPatient>(Error.NotFound("Patient.NotFound", $"Patient '{request.Id}' was not found."));

        var identifiers = new List<FhirIdentifier> { new("urn:greenland-his:mrn", patient.Mrn) };

        if (!string.IsNullOrWhiteSpace(patient.NationalId))
            identifiers.Add(new FhirIdentifier("urn:greenland-his:national-id", patient.NationalId));

        var given = new List<string> { patient.FirstName };

        if (!string.IsNullOrWhiteSpace(patient.MiddleName))
            given.Add(patient.MiddleName);

        var telecom = new List<FhirContactPoint>();

        if (!string.IsNullOrWhiteSpace(patient.PhoneNumber))
            telecom.Add(new FhirContactPoint("phone", patient.PhoneNumber));

        if (!string.IsNullOrWhiteSpace(patient.Email))
            telecom.Add(new FhirContactPoint("email", patient.Email));

        var address = new List<FhirAddress>();

        if (!string.IsNullOrWhiteSpace(patient.AddressLine) || !string.IsNullOrWhiteSpace(patient.City))
        {
            address.Add(new FhirAddress(
                string.IsNullOrWhiteSpace(patient.AddressLine) ? null : [patient.AddressLine],
                string.IsNullOrWhiteSpace(patient.City) ? null : patient.City));
        }

        var resource = new FhirPatient(
            "Patient",
            patient.Id.ToString(),
            identifiers,
            patient.IsActive,
            [new FhirHumanName(patient.LastName, given)],
            ToFhirGender(patient.BiologicalSex),
            patient.DateOfBirth.ToString("yyyy-MM-dd"),
            telecom,
            address);

        await FhirChartAccessAudit.RecordAsync(
            auditService, currentUser, patient.Id, patient.ConfidentialityLevel,
            nameof(Patient), patient.Id, "Patient", cancellationToken);

        return Result.Success(resource);
    }

    private static string ToFhirGender(BiologicalSex sex) => sex switch
    {
        BiologicalSex.Male => "male",
        BiologicalSex.Female => "female",
        BiologicalSex.Other => "other",
        _ => "unknown",
    };
}
