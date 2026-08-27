namespace GreenLand.Application.Features.Emr.ClinicalReference.DTOs;

/// <summary>
/// The one lookup shape every clinical autocomplete consumes (policy §40): the UI shows the
/// localized name (+ Detail context line) and submits the Id. Detail varies by source —
/// medication strength/form, radiology modality/region, diagnosis chapter, lab specimen.
/// </summary>
public sealed record ClinicalLookupItemDto(
    Guid Id,
    string Code,
    string NameEn,
    string? NameAr,
    string? Detail);

public sealed record ClinicalCatalogDto(
    Guid Id,
    string Code,
    string NameEn,
    string? NameAr,
    string? Description,
    bool IsSystem,
    bool IsActive,
    int ItemCount);

public sealed record ClinicalCatalogItemDto(
    Guid Id,
    Guid CatalogId,
    string Code,
    string NameEn,
    string? NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    Guid? ParentId,
    string? SynonymsCsv,
    string? StandardCode,
    string? CodingSystem,
    bool IsActive,
    int DisplayOrder,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo);

public sealed record DiagnosisDefinitionDto(
    Guid Id, string Code, string NameEn, string? NameAr, string? Chapter, string? SynonymsCsv,
    string? StandardCode, string? CodingSystem, string? CodingSystemVersion, bool IsActive, int DisplayOrder);

public sealed record MedicationDefinitionDto(
    Guid Id, string Code, string NameEn, string? NameAr, string? GenericName, string? BrandName,
    string? Form, string? Strength, string? DefaultRouteCode, string? DefaultDoseUnitCode,
    bool IsHighAlert, bool IsControlled, string? SynonymsCsv, string? StandardCode, string? CodingSystem,
    bool IsActive, int DisplayOrder);

public sealed record ProcedureDefinitionDto(
    Guid Id, string Code, string NameEn, string? NameAr, string? Category, string? Specialty,
    int? DefaultDurationMinutes, bool IsSurgical, bool RequiresAnesthesia, bool RequiresOperatingRoom,
    bool RequiresConsent, string? SynonymsCsv, string? StandardCode, string? CodingSystem,
    bool IsActive, int DisplayOrder);

public sealed record LabTestDefinitionDto(
    Guid Id, string Code, string NameEn, string? NameAr, string? Category, string? SpecimenType,
    string? DefaultUnitCode, string? ReferenceRangeLow, string? ReferenceRangeHigh,
    string? SynonymsCsv, string? StandardCode, string? CodingSystem, bool IsActive, int DisplayOrder);

public sealed record RadiologyStudyDefinitionDto(
    Guid Id, string Code, string NameEn, string? NameAr, string Modality, string? BodyRegion,
    bool RequiresContrast, string? SynonymsCsv, string? StandardCode, string? CodingSystem,
    bool IsActive, int DisplayOrder);
