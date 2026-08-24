using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A version-controlled job description for a <see cref="Job"/> (spec §29). New versions supersede the prior Active one on activation, mirroring <see cref="EmploymentContract"/>'s version/supersede pattern -- the prior version stays authoritative until the new one is actually activated.</summary>
public sealed class JobDescription : AuditableEntity
{
    public Guid JobId { get; private set; }

    public int Version { get; private set; }

    public Guid? SupersedesJobDescriptionId { get; private set; }

    public string Purpose { get; private set; } = null!;

    public string? Duties { get; private set; }

    public string? Responsibilities { get; private set; }

    public string? Authorities { get; private set; }

    public string? ReportingRelationships { get; private set; }

    public string? RequiredEducation { get; private set; }

    public string? RequiredExperience { get; private set; }

    public string? RequiredSkills { get; private set; }

    public string? RequiredCertifications { get; private set; }

    public string? RequiredLicenses { get; private set; }

    public string? RequiredCompetencies { get; private set; }

    public string? Kpis { get; private set; }

    public string? PhysicalRequirements { get; private set; }

    public string? WorkingConditions { get; private set; }

    public string? RiskExposure { get; private set; }

    public JobDescriptionStatus Status { get; private set; }

    private JobDescription()
    {
    }

    public static JobDescription Create(
        Guid jobId, string purpose, string? duties, string? responsibilities, string? authorities, string? reportingRelationships,
        string? requiredEducation, string? requiredExperience, string? requiredSkills, string? requiredCertifications,
        string? requiredLicenses, string? requiredCompetencies, string? kpis, string? physicalRequirements,
        string? workingConditions, string? riskExposure, int version = 1, Guid? supersedesJobDescriptionId = null)
    {
        if (jobId == Guid.Empty)
            throw new ArgumentException("Job is required.", nameof(jobId));

        if (string.IsNullOrWhiteSpace(purpose))
            throw new ArgumentException("Purpose is required.", nameof(purpose));

        return new JobDescription
        {
            JobId = jobId,
            Version = version,
            SupersedesJobDescriptionId = supersedesJobDescriptionId,
            Purpose = purpose.Trim(),
            Duties = string.IsNullOrWhiteSpace(duties) ? null : duties.Trim(),
            Responsibilities = string.IsNullOrWhiteSpace(responsibilities) ? null : responsibilities.Trim(),
            Authorities = string.IsNullOrWhiteSpace(authorities) ? null : authorities.Trim(),
            ReportingRelationships = string.IsNullOrWhiteSpace(reportingRelationships) ? null : reportingRelationships.Trim(),
            RequiredEducation = string.IsNullOrWhiteSpace(requiredEducation) ? null : requiredEducation.Trim(),
            RequiredExperience = string.IsNullOrWhiteSpace(requiredExperience) ? null : requiredExperience.Trim(),
            RequiredSkills = string.IsNullOrWhiteSpace(requiredSkills) ? null : requiredSkills.Trim(),
            RequiredCertifications = string.IsNullOrWhiteSpace(requiredCertifications) ? null : requiredCertifications.Trim(),
            RequiredLicenses = string.IsNullOrWhiteSpace(requiredLicenses) ? null : requiredLicenses.Trim(),
            RequiredCompetencies = string.IsNullOrWhiteSpace(requiredCompetencies) ? null : requiredCompetencies.Trim(),
            Kpis = string.IsNullOrWhiteSpace(kpis) ? null : kpis.Trim(),
            PhysicalRequirements = string.IsNullOrWhiteSpace(physicalRequirements) ? null : physicalRequirements.Trim(),
            WorkingConditions = string.IsNullOrWhiteSpace(workingConditions) ? null : workingConditions.Trim(),
            RiskExposure = string.IsNullOrWhiteSpace(riskExposure) ? null : riskExposure.Trim(),
            Status = JobDescriptionStatus.Draft
        };
    }

    public void Activate()
    {
        if (Status != JobDescriptionStatus.Draft)
            throw new InvalidOperationException("Only a draft job description can be activated.");

        Status = JobDescriptionStatus.Active;
    }

    public void MarkSuperseded()
    {
        if (Status != JobDescriptionStatus.Active)
            throw new InvalidOperationException("Only an active job description can be superseded.");

        Status = JobDescriptionStatus.Superseded;
    }
}
