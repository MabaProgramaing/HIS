using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A job (e.g. "ICU Registered Nurse") -- distinct from <see cref="Position"/>, which is one budgeted
/// seat for a job within a department. RequiredSkills is free text for now; it becomes a proper link
/// to the Competency catalog once Competency Management (spec §30) exists.
/// </summary>
public sealed class Job : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public Guid JobFamilyId { get; private set; }

    public Guid? JobGradeId { get; private set; }

    public string? JobFunction { get; private set; }

    public string? JobCategory { get; private set; }

    public string? JobLevel { get; private set; }

    public string? CareerLevel { get; private set; }

    public string? Description { get; private set; }

    public string? Responsibilities { get; private set; }

    public string? RequiredQualifications { get; private set; }

    public string? RequiredEducation { get; private set; }

    public int? MinimumExperienceYears { get; private set; }

    public string? RequiredSkills { get; private set; }

    public string? WorkingConditions { get; private set; }

    public string? PhysicalRequirements { get; private set; }

    public RiskClassification RiskClassification { get; private set; }

    public bool IsActive { get; private set; }

    private Job()
    {
    }

    public static Job Create(
        string code,
        string name,
        Guid jobFamilyId,
        Guid? jobGradeId = null,
        string? arabicName = null,
        string? jobFunction = null,
        string? jobCategory = null,
        string? jobLevel = null,
        string? careerLevel = null,
        string? description = null,
        string? responsibilities = null,
        string? requiredQualifications = null,
        string? requiredEducation = null,
        int? minimumExperienceYears = null,
        string? requiredSkills = null,
        string? workingConditions = null,
        string? physicalRequirements = null,
        RiskClassification riskClassification = RiskClassification.NotApplicable)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Job code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Job name is required.", nameof(name));

        if (jobFamilyId == Guid.Empty)
            throw new ArgumentException("Job family is required.", nameof(jobFamilyId));

        if (minimumExperienceYears is < 0)
            throw new ArgumentException("Minimum experience years cannot be negative.", nameof(minimumExperienceYears));

        return new Job
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            JobFamilyId = jobFamilyId,
            JobGradeId = jobGradeId,
            JobFunction = string.IsNullOrWhiteSpace(jobFunction) ? null : jobFunction.Trim(),
            JobCategory = string.IsNullOrWhiteSpace(jobCategory) ? null : jobCategory.Trim(),
            JobLevel = string.IsNullOrWhiteSpace(jobLevel) ? null : jobLevel.Trim(),
            CareerLevel = string.IsNullOrWhiteSpace(careerLevel) ? null : careerLevel.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Responsibilities = string.IsNullOrWhiteSpace(responsibilities) ? null : responsibilities.Trim(),
            RequiredQualifications = string.IsNullOrWhiteSpace(requiredQualifications) ? null : requiredQualifications.Trim(),
            RequiredEducation = string.IsNullOrWhiteSpace(requiredEducation) ? null : requiredEducation.Trim(),
            MinimumExperienceYears = minimumExperienceYears,
            RequiredSkills = string.IsNullOrWhiteSpace(requiredSkills) ? null : requiredSkills.Trim(),
            WorkingConditions = string.IsNullOrWhiteSpace(workingConditions) ? null : workingConditions.Trim(),
            PhysicalRequirements = string.IsNullOrWhiteSpace(physicalRequirements) ? null : physicalRequirements.Trim(),
            RiskClassification = riskClassification,
            IsActive = true
        };
    }

    public void Update(
        string name,
        Guid jobFamilyId,
        Guid? jobGradeId,
        string? arabicName,
        string? jobFunction,
        string? jobCategory,
        string? jobLevel,
        string? careerLevel,
        string? description,
        string? responsibilities,
        string? requiredQualifications,
        string? requiredEducation,
        int? minimumExperienceYears,
        string? requiredSkills,
        string? workingConditions,
        string? physicalRequirements,
        RiskClassification riskClassification)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Job name is required.", nameof(name));

        if (jobFamilyId == Guid.Empty)
            throw new ArgumentException("Job family is required.", nameof(jobFamilyId));

        if (minimumExperienceYears is < 0)
            throw new ArgumentException("Minimum experience years cannot be negative.", nameof(minimumExperienceYears));

        Name = name.Trim();
        JobFamilyId = jobFamilyId;
        JobGradeId = jobGradeId;
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        JobFunction = string.IsNullOrWhiteSpace(jobFunction) ? null : jobFunction.Trim();
        JobCategory = string.IsNullOrWhiteSpace(jobCategory) ? null : jobCategory.Trim();
        JobLevel = string.IsNullOrWhiteSpace(jobLevel) ? null : jobLevel.Trim();
        CareerLevel = string.IsNullOrWhiteSpace(careerLevel) ? null : careerLevel.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Responsibilities = string.IsNullOrWhiteSpace(responsibilities) ? null : responsibilities.Trim();
        RequiredQualifications = string.IsNullOrWhiteSpace(requiredQualifications) ? null : requiredQualifications.Trim();
        RequiredEducation = string.IsNullOrWhiteSpace(requiredEducation) ? null : requiredEducation.Trim();
        MinimumExperienceYears = minimumExperienceYears;
        RequiredSkills = string.IsNullOrWhiteSpace(requiredSkills) ? null : requiredSkills.Trim();
        WorkingConditions = string.IsNullOrWhiteSpace(workingConditions) ? null : workingConditions.Trim();
        PhysicalRequirements = string.IsNullOrWhiteSpace(physicalRequirements) ? null : physicalRequirements.Trim();
        RiskClassification = riskClassification;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
