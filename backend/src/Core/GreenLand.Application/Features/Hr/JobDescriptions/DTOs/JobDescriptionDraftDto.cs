namespace GreenLand.Application.Features.Hr.JobDescriptions.DTOs;

/// <summary>An AI-generated draft (spec §160 "Job Description Assistance") shaped exactly like
/// <see cref="Commands.CreateJobDescription.CreateJobDescriptionCommand"/> minus JobId -- the frontend feeds
/// this straight into the existing "New Version" form for the HR user to review and edit before saving through
/// the existing, unrelated create command. The AI never writes a JobDescription record directly.</summary>
public sealed record JobDescriptionDraftDto(
    string Purpose,
    string? Duties,
    string? Responsibilities,
    string? Authorities,
    string? ReportingRelationships,
    string? RequiredEducation,
    string? RequiredExperience,
    string? RequiredSkills,
    string? RequiredCertifications,
    string? RequiredLicenses,
    string? RequiredCompetencies,
    string? Kpis,
    string? PhysicalRequirements,
    string? WorkingConditions,
    string? RiskExposure);
