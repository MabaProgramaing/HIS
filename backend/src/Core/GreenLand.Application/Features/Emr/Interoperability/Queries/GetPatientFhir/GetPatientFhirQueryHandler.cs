using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;
using GreenLand.Application.Features.Emr.Patients;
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
///
/// <para>
/// <b>And gated since HIS-177, which closed a bypass that existed for one day.</b> HIS-149 made the
/// internal chart read <em>refuse</em> a <c>Sensitive</c> or <c>Restricted</c> patient without
/// <c>emr:patients:restricted:read</c>; this route was gated on the base <c>emr:patients:read</c> alone,
/// so <b>a caller refused at <c>/api/v1/emr/patients/{id}</c> could export the same patient here</b> — and,
/// since HIS-152, with an audit row recording that they had. The check is
/// <see cref="PatientConfidentialityGate"/>'s, not a second copy of it: two doors that decide the same
/// question must not each hold their own answer, which is the whole reason this bypass existed.
/// </para>
///
/// <para>
/// <b>Since HIS-187 the check arrives through the audit door.</b> Twelve sibling FHIR routes needed the
/// same gate, and <c>FhirChartAccessAudit.GateAndRecordAsync</c> now does both — so a handler cannot record
/// an export without having gated it. This route reads the same as the others rather than being the one
/// that spells the pair out.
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

        // One call, gate and record together (HIS-187). This route was gated by HIS-177 with an explicit
        // PatientConfidentialityGate call and audited with a second one; the twelve other FHIR routes needed
        // the same check, and fusing it into the audit door is what stops a thirteenth route from being able
        // to record an export it never gated. The check, the denial row and the error are HIS-177's,
        // unchanged -- only the number of call sites moved.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
                auditService, currentUser, patient.Id, patient.ConfidentialityLevel,
                nameof(Patient), patient.Id, "Patient", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirPatient>(denied);
        }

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
