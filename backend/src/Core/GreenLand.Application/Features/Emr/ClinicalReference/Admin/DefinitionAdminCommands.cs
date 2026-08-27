using FluentValidation;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Admin;

// Administration of the five dedicated definition masters (policy §5). All follow the same
// pattern: create, update (never touching Code), and activate/deactivate — no deletes.

public sealed record CreateDiagnosisDefinitionCommand(
    string Code, string NameEn, string? NameAr, string? Chapter, string? SynonymsCsv,
    string? StandardCode, string? CodingSystem, string? CodingSystemVersion)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record UpdateDiagnosisDefinitionCommand(
    Guid Id, string NameEn, string? NameAr, string? Chapter, string? SynonymsCsv,
    string? StandardCode, string? CodingSystem, string? CodingSystemVersion, int DisplayOrder)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record CreateMedicationDefinitionCommand(
    string Code, string NameEn, string? NameAr, string? GenericName, string? BrandName,
    string? Form, string? Strength, string? DefaultRouteCode, string? DefaultDoseUnitCode,
    bool IsHighAlert, bool IsControlled, string? SynonymsCsv, string? StandardCode, string? CodingSystem)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record UpdateMedicationDefinitionCommand(
    Guid Id, string NameEn, string? NameAr, string? GenericName, string? BrandName,
    string? Form, string? Strength, string? DefaultRouteCode, string? DefaultDoseUnitCode,
    bool IsHighAlert, bool IsControlled, string? SynonymsCsv, string? StandardCode,
    string? CodingSystem, int DisplayOrder)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record CreateProcedureDefinitionCommand(
    string Code, string NameEn, string? NameAr, string? Category, string? Specialty,
    int? DefaultDurationMinutes, bool IsSurgical, bool RequiresAnesthesia,
    bool RequiresOperatingRoom, bool RequiresConsent, string? SynonymsCsv,
    string? StandardCode, string? CodingSystem)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record UpdateProcedureDefinitionCommand(
    Guid Id, string NameEn, string? NameAr, string? Category, string? Specialty,
    int? DefaultDurationMinutes, bool IsSurgical, bool RequiresAnesthesia,
    bool RequiresOperatingRoom, bool RequiresConsent, string? SynonymsCsv,
    string? StandardCode, string? CodingSystem, int DisplayOrder)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record CreateLabTestDefinitionCommand(
    string Code, string NameEn, string? NameAr, string? Category, string? SpecimenType,
    string? DefaultUnitCode, string? ReferenceRangeLow, string? ReferenceRangeHigh,
    string? SynonymsCsv, string? StandardCode, string? CodingSystem)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record UpdateLabTestDefinitionCommand(
    Guid Id, string NameEn, string? NameAr, string? Category, string? SpecimenType,
    string? DefaultUnitCode, string? ReferenceRangeLow, string? ReferenceRangeHigh,
    string? SynonymsCsv, string? StandardCode, string? CodingSystem, int DisplayOrder)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record CreateRadiologyStudyDefinitionCommand(
    string Code, string NameEn, string Modality, string? NameAr, string? BodyRegion,
    bool RequiresContrast, string? SynonymsCsv, string? StandardCode, string? CodingSystem)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record UpdateRadiologyStudyDefinitionCommand(
    Guid Id, string NameEn, string? NameAr, string Modality, string? BodyRegion,
    bool RequiresContrast, string? SynonymsCsv, string? StandardCode, string? CodingSystem, int DisplayOrder)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

/// <summary>One activation toggle for any of the five definition masters.</summary>
public sealed record SetClinicalDefinitionActiveCommand(ClinicalDefinitionKind Kind, Guid Id, bool IsActive)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public enum ClinicalDefinitionKind
{
    Diagnosis = 1,
    Medication = 2,
    Procedure = 3,
    LabTest = 4,
    RadiologyStudy = 5,
}

public sealed class CreateDiagnosisDefinitionCommandValidator : AbstractValidator<CreateDiagnosisDefinitionCommand>
{
    public CreateDiagnosisDefinitionCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(500);
        RuleFor(x => x.NameAr).MaximumLength(500);
        RuleFor(x => x.Chapter).MaximumLength(200);
        RuleFor(x => x.SynonymsCsv).MaximumLength(1000);
    }
}

public sealed class CreateMedicationDefinitionCommandValidator : AbstractValidator<CreateMedicationDefinitionCommand>
{
    public CreateMedicationDefinitionCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(300);
        RuleFor(x => x.NameAr).MaximumLength(300);
        RuleFor(x => x.Strength).MaximumLength(100);
        RuleFor(x => x.Form).MaximumLength(100);
        RuleFor(x => x.SynonymsCsv).MaximumLength(1000);
    }
}

public sealed class CreateProcedureDefinitionCommandValidator : AbstractValidator<CreateProcedureDefinitionCommand>
{
    public CreateProcedureDefinitionCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(500);
        RuleFor(x => x.NameAr).MaximumLength(500);
        RuleFor(x => x.DefaultDurationMinutes).GreaterThan(0).When(x => x.DefaultDurationMinutes is not null);
        RuleFor(x => x.SynonymsCsv).MaximumLength(1000);
    }
}

public sealed class CreateLabTestDefinitionCommandValidator : AbstractValidator<CreateLabTestDefinitionCommand>
{
    public CreateLabTestDefinitionCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(300);
        RuleFor(x => x.NameAr).MaximumLength(300);
        RuleFor(x => x.SynonymsCsv).MaximumLength(1000);
    }
}

public sealed class CreateRadiologyStudyDefinitionCommandValidator : AbstractValidator<CreateRadiologyStudyDefinitionCommand>
{
    public CreateRadiologyStudyDefinitionCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Modality).NotEmpty().MaximumLength(20);
        RuleFor(x => x.SynonymsCsv).MaximumLength(1000);
    }
}
