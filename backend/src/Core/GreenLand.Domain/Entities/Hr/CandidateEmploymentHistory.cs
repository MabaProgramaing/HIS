using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

public sealed class CandidateEmploymentHistory : AuditableEntity
{
    public Guid CandidateId { get; private set; }

    public string EmployerName { get; private set; } = null!;

    public string JobTitle { get; private set; } = null!;

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public bool IsCurrent { get; private set; }

    public string? Responsibilities { get; private set; }

    private CandidateEmploymentHistory()
    {
    }

    public static CandidateEmploymentHistory Create(
        Guid candidateId, string employerName, string jobTitle, DateOnly startDate, DateOnly? endDate, bool isCurrent, string? responsibilities)
    {
        if (candidateId == Guid.Empty)
            throw new ArgumentException("Candidate is required.", nameof(candidateId));

        if (string.IsNullOrWhiteSpace(employerName))
            throw new ArgumentException("Employer name is required.", nameof(employerName));

        if (string.IsNullOrWhiteSpace(jobTitle))
            throw new ArgumentException("Job title is required.", nameof(jobTitle));

        if (endDate is not null && endDate < startDate)
            throw new ArgumentException("End date cannot be before the start date.", nameof(endDate));

        if (isCurrent && endDate is not null)
            throw new ArgumentException("A current role cannot have an end date.", nameof(endDate));

        return new CandidateEmploymentHistory
        {
            CandidateId = candidateId,
            EmployerName = employerName.Trim(),
            JobTitle = jobTitle.Trim(),
            StartDate = startDate,
            EndDate = endDate,
            IsCurrent = isCurrent,
            Responsibilities = string.IsNullOrWhiteSpace(responsibilities) ? null : responsibilities.Trim()
        };
    }
}
