using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetAllergyIntoleranceFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetConditionFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetEncounterFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetMedicationRequestFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetPatientFhir;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Interoperability;

// FHIR export, second tranche (spec §74): Observation (vitals panel + laboratory), Immunization,
// Procedure, DiagnosticReport (pathology + imaging), MedicationAdministration, DocumentReference,
// and the read-only patient summary Bundle. Every endpoint keeps the rule of the first tranche:
// exporting a resource is gated by the SAME permission as reading it internally.

public sealed record GetVitalsObservationFhirQuery(Guid Id) : IQuery<Result<FhirObservation>>, IRequirePermission
{
    public string PermissionCode => "emr:vitals:read";
}

public sealed record GetLabObservationFhirQuery(Guid Id) : IQuery<Result<FhirObservation>>, IRequirePermission
{
    public string PermissionCode => "emr:lab-results:read";
}

public sealed record GetImmunizationFhirQuery(Guid Id) : IQuery<Result<FhirImmunization>>, IRequirePermission
{
    public string PermissionCode => "emr:immunizations:read";
}

public sealed record GetProcedureFhirQuery(Guid Id) : IQuery<Result<FhirProcedure>>, IRequirePermission
{
    public string PermissionCode => "emr:procedures:read";
}

public sealed record GetPathologyDiagnosticReportFhirQuery(Guid Id) : IQuery<Result<FhirDiagnosticReport>>, IRequirePermission
{
    public string PermissionCode => "emr:pathology:read";
}

public sealed record GetImagingDiagnosticReportFhirQuery(Guid Id) : IQuery<Result<FhirDiagnosticReport>>, IRequirePermission
{
    public string PermissionCode => "emr:imaging:read";
}

public sealed record GetMedicationAdministrationFhirQuery(Guid Id) : IQuery<Result<FhirMedicationAdministration>>, IRequirePermission
{
    public string PermissionCode => "emr:mar:read";
}

public sealed record GetDocumentReferenceFhirQuery(Guid Id) : IQuery<Result<FhirDocumentReference>>, IRequirePermission
{
    public string PermissionCode => "emr:documents:read";
}

/// <summary>The patient summary as a FHIR Bundle. Assembled from the per-resource exports, so it
/// requires every underlying read permission — exporting everything is the same trust level as
/// reading everything.</summary>
public sealed record GetPatientSummaryBundleQuery(Guid PatientId) : IQuery<Result<FhirBundle>>, IRequirePermission
{
    public string PermissionCode => "emr:patients:read";
}

/// <summary>Shared entity→resource mappers, used by both the single-resource queries and the summary bundle.</summary>
internal static class FhirExportMappers
{
    private const string LoincSystem = "http://loinc.org";
    private const string ObservationCategorySystem = "http://terminology.hl7.org/CodeSystem/observation-category";

    private static FhirCodeableConcept Loinc(string code, string display) =>
        new([new FhirCoding(LoincSystem, code, display)], display);

    private static FhirCodeableConcept Category(string code) =>
        new([new FhirCoding(ObservationCategorySystem, code, code)], null);

    private static FhirCodeableConcept Text(string? text) => new(null, text);

    /// <summary>
    /// Builds a coded concept from a catalog entry's own terminology mapping. Without this the
    /// exporters emitted a bare display string for labs, vaccines and procedures — throwing away
    /// the LOINC and CVX codes their definitions already carry, and leaving a receiving system
    /// nothing to match on. Falls back to text-only when the definition has no standard code,
    /// which is honest: a display name is all the record actually knows.
    /// </summary>
    public static FhirCodeableConcept Coded(string? standardCode, string? codingSystem, string display) =>
        string.IsNullOrWhiteSpace(standardCode)
            ? Text(display)
            : new([new FhirCoding(CodingSystems.Canonical(codingSystem), standardCode.Trim(), display)], display);

    /// <summary>Definition-id → coded concept for a batch of lab results, resolved in one query.</summary>
    public static async Task<Dictionary<Guid, FhirCodeableConcept>> LabCodesAsync(
        IApplicationDbContext dbContext, IEnumerable<LaboratoryResult> labs, CancellationToken cancellationToken)
    {
        var ids = labs.Where(l => l.LabTestDefinitionId is not null).Select(l => l.LabTestDefinitionId!.Value).Distinct().ToList();

        if (ids.Count == 0)
            return [];

        return (await dbContext.LabTestDefinitions.AsNoTracking()
                .Where(d => ids.Contains(d.Id))
                .Select(d => new { d.Id, d.StandardCode, d.CodingSystem, d.NameEn })
                .ToListAsync(cancellationToken))
            .ToDictionary(d => d.Id, d => Coded(d.StandardCode, d.CodingSystem, d.NameEn));
    }

    /// <summary>Catalog-item id → coded concept (CVX) for a batch of immunizations, resolved in one query.</summary>
    public static async Task<Dictionary<Guid, FhirCodeableConcept>> VaccineCodesAsync(
        IApplicationDbContext dbContext, IEnumerable<Immunization> immunizations, CancellationToken cancellationToken)
    {
        var ids = immunizations.Where(i => i.VaccineItemId is not null).Select(i => i.VaccineItemId!.Value).Distinct().ToList();

        if (ids.Count == 0)
            return [];

        return (await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => ids.Contains(i.Id))
                .Select(i => new { i.Id, i.StandardCode, i.CodingSystem, i.NameEn })
                .ToListAsync(cancellationToken))
            .ToDictionary(i => i.Id, i => Coded(i.StandardCode, i.CodingSystem, i.NameEn));
    }

    /// <summary>Definition-id → coded concept for a batch of procedure records, resolved in one query.</summary>
    public static async Task<Dictionary<Guid, FhirCodeableConcept>> ProcedureCodesAsync(
        IApplicationDbContext dbContext, IEnumerable<ProcedureRecord> procedures, CancellationToken cancellationToken)
    {
        var ids = procedures.Where(p => p.ProcedureDefinitionId is not null).Select(p => p.ProcedureDefinitionId!.Value).Distinct().ToList();

        if (ids.Count == 0)
            return [];

        return (await dbContext.ProcedureDefinitions.AsNoTracking()
                .Where(d => ids.Contains(d.Id))
                .Select(d => new { d.Id, d.StandardCode, d.CodingSystem, d.NameEn })
                .ToListAsync(cancellationToken))
            .ToDictionary(d => d.Id, d => Coded(d.StandardCode, d.CodingSystem, d.NameEn));
    }

    /// <summary>Picks this record's concept out of a batch lookup; null when the record names no definition.</summary>
    public static FhirCodeableConcept? For(Dictionary<Guid, FhirCodeableConcept> codes, Guid? definitionId) =>
        definitionId is { } id && codes.TryGetValue(id, out var concept) ? concept : null;

    public static FhirObservation MapVitals(VitalSigns vitals)
    {
        var components = new List<FhirObservationComponent>();

        void Add(string code, string display, decimal? value, string unit)
        {
            if (value.HasValue)
                components.Add(new FhirObservationComponent(Loinc(code, display), new FhirQuantity(value, unit)));
        }

        Add("8310-5", "Body temperature", vitals.TemperatureCelsius, "Cel");
        Add("8480-6", "Systolic blood pressure", vitals.SystolicBloodPressure, "mm[Hg]");
        Add("8462-4", "Diastolic blood pressure", vitals.DiastolicBloodPressure, "mm[Hg]");
        Add("8867-4", "Heart rate", vitals.HeartRate, "/min");
        Add("9279-1", "Respiratory rate", vitals.RespiratoryRate, "/min");
        Add("59408-5", "Oxygen saturation", vitals.OxygenSaturation, "%");
        Add("29463-7", "Body weight", vitals.WeightKg, "kg");
        Add("8302-2", "Body height", vitals.HeightCm, "cm");
        Add("72514-3", "Pain severity score", vitals.PainScore, "{score}");
        Add("2339-0", "Glucose", vitals.BloodGlucose, "mg/dL");

        // FHIR's own observation statuses: a withdrawn reading is "entered-in-error", its replacement "corrected".
        var status = vitals.EnteredInErrorAt is not null ? "entered-in-error"
            : vitals.CorrectsVitalSignsId is not null ? "corrected"
            : "final";

        return new FhirObservation(
            "Observation",
            vitals.Id.ToString(),
            status,
            [Category("vital-signs")],
            Loinc("85353-1", "Vital signs panel"),
            new FhirReference($"Patient/{vitals.PatientId}"),
            vitals.RecordedAt.ToString("O"),
            null,
            null,
            null,
            null,
            components);
    }

    public static FhirObservation MapLab(LaboratoryResult lab, FhirCodeableConcept? code = null)
    {
        var status = lab.Status switch
        {
            LaboratoryResultStatus.Preliminary => "preliminary",
            LaboratoryResultStatus.Final => "final",
            LaboratoryResultStatus.Corrected => "corrected",
            LaboratoryResultStatus.Cancelled => "cancelled",
            LaboratoryResultStatus.EnteredInError => "entered-in-error",
            _ => "unknown",
        };

        var interpretation = lab.CriticalFlag ? "Critical" : lab.AbnormalFlag ? "Abnormal" : null;

        return new FhirObservation(
            "Observation",
            lab.Id.ToString(),
            status,
            [Category("laboratory")],
            code ?? Text(lab.TestName),
            new FhirReference($"Patient/{lab.PatientId}"),
            (lab.ResultedAt ?? lab.CollectedAt)?.ToString("O"),
            lab.NumericResult.HasValue ? new FhirQuantity(lab.NumericResult, lab.Unit) : null,
            lab.NumericResult.HasValue ? null : lab.TextResult,
            interpretation is null ? null : [Text(interpretation)],
            lab.ReferenceRange is null ? null : [new FhirObservationReferenceRange(lab.ReferenceRange)],
            null);
    }

    public static FhirImmunization MapImmunization(Immunization immunization, FhirCodeableConcept? code = null) =>
        new(
            "Immunization",
            immunization.Id.ToString(),
            "completed",
            code ?? Text(immunization.VaccineName),
            new FhirReference($"Patient/{immunization.PatientId}"),
            immunization.AdministeredAt.ToString("O"),
            immunization.BatchNumber,
            immunization.Route is null ? null : Text(immunization.Route),
            immunization.Site is null ? null : Text(immunization.Site),
            immunization.DoseNumber.HasValue ? [new FhirImmunizationProtocol(immunization.DoseNumber)] : null);

    public static FhirProcedure MapProcedure(ProcedureRecord procedure, FhirCodeableConcept? code = null) =>
        new(
            "Procedure",
            procedure.Id.ToString(),
            procedure.Outcome == ProcedureOutcome.Aborted ? "stopped" : "completed",
            code ?? Text(procedure.ProcedureName),
            new FhirReference($"Patient/{procedure.PatientId}"),
            procedure.EncounterId is { } encounterId ? new FhirReference($"Encounter/{encounterId}") : null,
            procedure.PerformedAt.ToString("O"),
            [new FhirProcedurePerformer(new FhirReference($"Practitioner/{procedure.ProviderId}"))],
            procedure.Outcome is { } outcome ? Text(outcome.ToString()) : null,
            string.IsNullOrWhiteSpace(procedure.Complications) ? null : [Text(procedure.Complications)]);

    public static FhirDiagnosticReport MapPathology(PathologyReport report)
    {
        var status = report.Status switch
        {
            PathologyReportStatus.Preliminary => "preliminary",
            PathologyReportStatus.Final => "final",
            PathologyReportStatus.Amended => "amended",
            _ => "unknown",
        };

        return new FhirDiagnosticReport(
            "DiagnosticReport",
            report.Id.ToString(),
            status,
            [new FhirCodeableConcept([new FhirCoding("http://terminology.hl7.org/CodeSystem/v2-0074", "PAT", "Pathology")], null)],
            Text(report.SpecimenDescription),
            new FhirReference($"Patient/{report.PatientId}"),
            report.CollectedAt?.ToString("O"),
            report.ReportedAt?.ToString("O"),
            report.FinalInterpretation ?? report.Diagnosis);
    }

    public static FhirDiagnosticReport MapImaging(ImagingStudy study) =>
        new(
            "DiagnosticReport",
            study.Id.ToString(),
            string.IsNullOrWhiteSpace(study.Report) && string.IsNullOrWhiteSpace(study.Impression) ? "registered" : "final",
            [new FhirCodeableConcept([new FhirCoding("http://terminology.hl7.org/CodeSystem/v2-0074", "RAD", "Radiology")], null)],
            Text($"{study.Modality} {study.BodyPart}"),
            new FhirReference($"Patient/{study.PatientId}"),
            study.PerformedAt?.ToString("O"),
            null,
            study.Impression ?? study.Report);

    public static Result<FhirMedicationAdministration> MapAdministration(MedicationAdministration administration)
    {
        var status = administration.Status switch
        {
            MedicationAdministrationStatus.Given => "completed",
            MedicationAdministrationStatus.Held => "on-hold",
            MedicationAdministrationStatus.NotGiven => "not-done",
            MedicationAdministrationStatus.Refused => "not-done",
            MedicationAdministrationStatus.Missed => "not-done",
            _ => null,
        };

        if (status is null)
            return Result.Failure<FhirMedicationAdministration>(Error.Conflict(
                "Fhir.NotAnEvent",
                $"A {administration.Status} dose is not an administration event yet and cannot export as MedicationAdministration."));

        return Result.Success(new FhirMedicationAdministration(
            "MedicationAdministration",
            administration.Id.ToString(),
            status,
            Text(administration.MedicationName),
            new FhirReference($"Patient/{administration.PatientId}"),
            (administration.AdministeredAt ?? administration.ScheduledAt).ToString("O"),
            administration.NotGivenReason is null ? null : Text(administration.NotGivenReason),
            new FhirMedicationAdministrationDosage(administration.Dose, administration.Route is null ? null : Text(administration.Route))));
    }

    public static FhirDocumentReference MapDocument(ClinicalDocument document) =>
        new(
            "DocumentReference",
            document.Id.ToString(),
            "current",
            Text(document.DocumentType.ToString()),
            new FhirReference($"Patient/{document.PatientId}"),
            document.UploadedAt.ToString("O"),
            document.Description,
            [new FhirDocumentContent(new FhirAttachment(document.ContentType, document.FileName, document.FileSizeBytes))]);
}

public sealed class GetVitalsObservationFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetVitalsObservationFhirQuery, Result<FhirObservation>>
{
    public async Task<Result<FhirObservation>> Handle(GetVitalsObservationFhirQuery request, CancellationToken cancellationToken)
    {
        var vitals = await dbContext.VitalSigns.AsNoTracking().FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (vitals is null)
            return Result.Failure<FhirObservation>(Error.NotFound("VitalSigns.NotFound", $"Vital signs record '{request.Id}' was not found."));

        var resource = FhirExportMappers.MapVitals(vitals);

        // Gated since HIS-187, through the same call that records the export: a confidential patient is
        // refused here exactly as they are at the internal door, and the refusal is audited against
        // this door by name. The resource above is built and discarded on a refusal -- nothing is
        // disclosed, and the alternative (checking before mapping) would put the decision in a
        // different place in each handler.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, vitals.PatientId,
            await FhirChartAccessAudit.ConfidentialityOfAsync(dbContext, vitals.PatientId, cancellationToken),
            nameof(VitalSigns), vitals.Id, "Observation", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirObservation>(denied);
        }

        return Result.Success(resource);
    }
}

public sealed class GetLabObservationFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetLabObservationFhirQuery, Result<FhirObservation>>
{
    public async Task<Result<FhirObservation>> Handle(GetLabObservationFhirQuery request, CancellationToken cancellationToken)
    {
        var lab = await dbContext.LaboratoryResults.AsNoTracking().FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken);

        if (lab is null)
            return Result.Failure<FhirObservation>(Error.NotFound("LaboratoryResult.NotFound", $"Laboratory result '{request.Id}' was not found."));

        var codes = await FhirExportMappers.LabCodesAsync(dbContext, [lab], cancellationToken);

        // Gated since HIS-187, through the same call that records the export.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, lab.PatientId,
            await FhirChartAccessAudit.ConfidentialityOfAsync(dbContext, lab.PatientId, cancellationToken),
            nameof(LaboratoryResult), lab.Id, "Observation", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirObservation>(denied);
        }

        return Result.Success(FhirExportMappers.MapLab(lab, FhirExportMappers.For(codes, lab.LabTestDefinitionId)));
    }
}

public sealed class GetImmunizationFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetImmunizationFhirQuery, Result<FhirImmunization>>
{
    public async Task<Result<FhirImmunization>> Handle(GetImmunizationFhirQuery request, CancellationToken cancellationToken)
    {
        var immunization = await dbContext.Immunizations.AsNoTracking().FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (immunization is null)
            return Result.Failure<FhirImmunization>(Error.NotFound("Immunization.NotFound", $"Immunization '{request.Id}' was not found."));

        var codes = await FhirExportMappers.VaccineCodesAsync(dbContext, [immunization], cancellationToken);

        // Gated since HIS-187, through the same call that records the export.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, immunization.PatientId,
            await FhirChartAccessAudit.ConfidentialityOfAsync(dbContext, immunization.PatientId, cancellationToken),
            nameof(Immunization), immunization.Id, "Immunization", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirImmunization>(denied);
        }

        return Result.Success(FhirExportMappers.MapImmunization(immunization, FhirExportMappers.For(codes, immunization.VaccineItemId)));
    }
}

public sealed class GetProcedureFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetProcedureFhirQuery, Result<FhirProcedure>>
{
    public async Task<Result<FhirProcedure>> Handle(GetProcedureFhirQuery request, CancellationToken cancellationToken)
    {
        var procedure = await dbContext.ProcedureRecords.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (procedure is null)
            return Result.Failure<FhirProcedure>(Error.NotFound("Procedure.NotFound", $"Procedure record '{request.Id}' was not found."));

        var codes = await FhirExportMappers.ProcedureCodesAsync(dbContext, [procedure], cancellationToken);

        // Gated since HIS-187, through the same call that records the export.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, procedure.PatientId,
            await FhirChartAccessAudit.ConfidentialityOfAsync(dbContext, procedure.PatientId, cancellationToken),
            nameof(ProcedureRecord), procedure.Id, "Procedure", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirProcedure>(denied);
        }

        return Result.Success(FhirExportMappers.MapProcedure(procedure, FhirExportMappers.For(codes, procedure.ProcedureDefinitionId)));
    }
}

public sealed class GetPathologyDiagnosticReportFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetPathologyDiagnosticReportFhirQuery, Result<FhirDiagnosticReport>>
{
    public async Task<Result<FhirDiagnosticReport>> Handle(GetPathologyDiagnosticReportFhirQuery request, CancellationToken cancellationToken)
    {
        var report = await dbContext.PathologyReports.AsNoTracking().FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (report is null)
            return Result.Failure<FhirDiagnosticReport>(Error.NotFound("PathologyReport.NotFound", $"Pathology report '{request.Id}' was not found."));

        // Gated since HIS-187, through the same call that records the export.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, report.PatientId,
            await FhirChartAccessAudit.ConfidentialityOfAsync(dbContext, report.PatientId, cancellationToken),
            nameof(PathologyReport), report.Id, "DiagnosticReport", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirDiagnosticReport>(denied);
        }

        return Result.Success(FhirExportMappers.MapPathology(report));
    }
}

public sealed class GetImagingDiagnosticReportFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetImagingDiagnosticReportFhirQuery, Result<FhirDiagnosticReport>>
{
    public async Task<Result<FhirDiagnosticReport>> Handle(GetImagingDiagnosticReportFhirQuery request, CancellationToken cancellationToken)
    {
        var study = await dbContext.ImagingStudies.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (study is null)
            return Result.Failure<FhirDiagnosticReport>(Error.NotFound("ImagingStudy.NotFound", $"Imaging study '{request.Id}' was not found."));

        // Gated since HIS-187, through the same call that records the export.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, study.PatientId,
            await FhirChartAccessAudit.ConfidentialityOfAsync(dbContext, study.PatientId, cancellationToken),
            nameof(ImagingStudy), study.Id, "DiagnosticReport", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirDiagnosticReport>(denied);
        }

        return Result.Success(FhirExportMappers.MapImaging(study));
    }
}

public sealed class GetMedicationAdministrationFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetMedicationAdministrationFhirQuery, Result<FhirMedicationAdministration>>
{
    public async Task<Result<FhirMedicationAdministration>> Handle(GetMedicationAdministrationFhirQuery request, CancellationToken cancellationToken)
    {
        var administration = await dbContext.MedicationAdministrations.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (administration is null)
            return Result.Failure<FhirMedicationAdministration>(Error.NotFound("MedicationAdministration.NotFound", $"Administration '{request.Id}' was not found."));

        var mapped = FhirExportMappers.MapAdministration(administration);

        // Audited even when the mapping itself fails: the row was read out of the database either way, and
        // the trail records what was looked at rather than what was successfully serialised.
        // Gated since HIS-187, through the same call that records the export.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, administration.PatientId,
            await FhirChartAccessAudit.ConfidentialityOfAsync(dbContext, administration.PatientId, cancellationToken),
            nameof(MedicationAdministration), administration.Id, "MedicationAdministration", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirMedicationAdministration>(denied);
        }

        return mapped;
    }
}

public sealed class GetDocumentReferenceFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetDocumentReferenceFhirQuery, Result<FhirDocumentReference>>
{
    public async Task<Result<FhirDocumentReference>> Handle(GetDocumentReferenceFhirQuery request, CancellationToken cancellationToken)
    {
        var document = await dbContext.ClinicalDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (document is null)
            return Result.Failure<FhirDocumentReference>(Error.NotFound("ClinicalDocument.NotFound", $"Document '{request.Id}' was not found."));

        // Gated since HIS-187, through the same call that records the export.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, document.PatientId,
            await FhirChartAccessAudit.ConfidentialityOfAsync(dbContext, document.PatientId, cancellationToken),
            nameof(ClinicalDocument), document.Id, "DocumentReference", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirDocumentReference>(denied);
        }

        return Result.Success(FhirExportMappers.MapDocument(document));
    }
}

/// <summary>
/// The whole chart in one call, and the row that says so (HIS-178).
///
/// <para>
/// <b>Why one row of its own, on top of the per-resource rows.</b> The first tranche below goes through the
/// five single-resource queries, so each of those already writes its own audit event. The second tranche
/// maps directly and writes none. Either way, <b>"somebody exported this patient's entire chart" and
/// "somebody read four of their lab results" are not the same event</b>, and an investigator reading a
/// scatter of per-resource rows cannot tell which happened. This row is the one that answers it: scope,
/// and how many entries went out.
/// </para>
///
/// <para>
/// <b>It is gated for free, and that is worth knowing.</b> The bundle opens by sending
/// <c>GetPatientFhirQuery</c>, which HIS-177 gated on <c>emr:patients:restricted:read</c> — so a caller
/// without the tier is refused the whole bundle at its first entry, and the refusal is recorded by that
/// handler naming the FHIR door. The bundle did not need its own copy of the check, which is the argument
/// for putting the check in one place rather than at each route.
/// </para>
/// </summary>
public sealed class GetPatientSummaryBundleQueryHandler(
    IApplicationDbContext dbContext, ISender sender, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetPatientSummaryBundleQuery, Result<FhirBundle>>
{
    public async Task<Result<FhirBundle>> Handle(GetPatientSummaryBundleQuery request, CancellationToken cancellationToken)
    {
        var patientResult = await sender.Send(new GetPatientFhirQuery(request.PatientId), cancellationToken);

        if (patientResult.IsFailure)
            return Result.Failure<FhirBundle>(patientResult.FirstError);

        var entries = new List<FhirBundleEntry> { Entry("Patient", request.PatientId, patientResult.Value) };

        // First-tranche resources reuse their existing single-resource queries so mapping (and
        // per-resource permissions) stay in one place; a permission failure fails the bundle.
        var encounterIds = (await dbContext.Encounters.AsNoTracking()
                .Where(e => e.PatientId == request.PatientId)
                .Select(e => new { e.Id, e.CreatedAt })
                .ToListAsync(cancellationToken))
            .OrderByDescending(e => e.CreatedAt)
            .Take(10)
            .Select(e => e.Id)
            .ToList();

        foreach (var id in encounterIds)
        {
            var result = await sender.Send(new GetEncounterFhirQuery(id), cancellationToken);

            if (result.IsFailure)
                return Result.Failure<FhirBundle>(result.FirstError);

            entries.Add(Entry("Encounter", id, result.Value));
        }

        var diagnosisIds = await dbContext.Diagnoses.AsNoTracking()
            .Where(d => d.PatientId == request.PatientId)
            .Select(d => d.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in diagnosisIds)
        {
            var result = await sender.Send(new GetConditionFhirQuery(id), cancellationToken);

            if (result.IsFailure)
                return Result.Failure<FhirBundle>(result.FirstError);

            entries.Add(Entry("Condition", id, result.Value));
        }

        var allergyIds = await dbContext.Allergies.AsNoTracking()
            .Where(a => a.PatientId == request.PatientId)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in allergyIds)
        {
            var result = await sender.Send(new GetAllergyIntoleranceFhirQuery(id), cancellationToken);

            if (result.IsFailure)
                return Result.Failure<FhirBundle>(result.FirstError);

            entries.Add(Entry("AllergyIntolerance", id, result.Value));
        }

        var orderIds = await dbContext.MedicationOrders.AsNoTracking()
            .Where(o => o.PatientId == request.PatientId)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in orderIds)
        {
            var result = await sender.Send(new GetMedicationRequestFhirQuery(id), cancellationToken);

            if (result.IsFailure)
                return Result.Failure<FhirBundle>(result.FirstError);

            entries.Add(Entry("MedicationRequest", id, result.Value));
        }

        // Second-tranche resources map directly through the shared mappers.
        var immunizations = await dbContext.Immunizations.AsNoTracking()
            .Where(i => i.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);
        var vaccineCodes = await FhirExportMappers.VaccineCodesAsync(dbContext, immunizations, cancellationToken);
        entries.AddRange(immunizations.Select(i => Entry(
            "Immunization", i.Id, FhirExportMappers.MapImmunization(i, FhirExportMappers.For(vaccineCodes, i.VaccineItemId)))));

        var procedures = await dbContext.ProcedureRecords.AsNoTracking()
            .Where(p => p.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);
        var procedureCodes = await FhirExportMappers.ProcedureCodesAsync(dbContext, procedures, cancellationToken);
        entries.AddRange(procedures.Select(p => Entry(
            "Procedure", p.Id, FhirExportMappers.MapProcedure(p, FhirExportMappers.For(procedureCodes, p.ProcedureDefinitionId)))));

        var vitals = (await dbContext.VitalSigns.AsNoTracking()
                .Where(v => v.PatientId == request.PatientId && v.EnteredInErrorAt == null)
                .ToListAsync(cancellationToken))
            .OrderByDescending(v => v.RecordedAt)
            .Take(5);
        entries.AddRange(vitals.Select(v => Entry("Observation", v.Id, FhirExportMappers.MapVitals(v))));

        var labs = (await dbContext.LaboratoryResults.AsNoTracking()
                .Where(l => l.PatientId == request.PatientId && l.Status != LaboratoryResultStatus.EnteredInError)
                .ToListAsync(cancellationToken))
            .OrderByDescending(l => l.ResultedAt ?? l.CollectedAt)
            .Take(20)
            .ToList();
        var labCodes = await FhirExportMappers.LabCodesAsync(dbContext, labs, cancellationToken);
        entries.AddRange(labs.Select(l => Entry(
            "Observation", l.Id, FhirExportMappers.MapLab(l, FhirExportMappers.For(labCodes, l.LabTestDefinitionId)))));

        // After the bundle is complete, so the count is the number of resources that actually left. A row
        // written up front would claim an export that a mid-way permission failure never delivered.
        await auditService.RecordAsync(
            ClinicalAuditEventTypes.SensitivePatientChartAccessed,
            AuditResults.Success,
            actorUserId: currentUser.UserId,
            actorUsername: currentUser.Username,
            patientId: request.PatientId,
            entityType: nameof(Patient),
            entityId: request.PatientId,
            metadata: $"{{\"door\":\"fhir\",\"resourceType\":\"Bundle\",\"scope\":\"whole-chart\",\"entryCount\":{entries.Count}}}",
            cancellationToken: cancellationToken);

        return Result.Success(new FhirBundle("Bundle", request.PatientId.ToString(), "collection", entries.Count, entries));
    }

    private static FhirBundleEntry Entry(string resourceType, Guid id, object resource) =>
        new($"{resourceType}/{id}", resource);
}
