using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Applications.Queries.GenerateCandidateMatch;

/// <summary>
/// AI Candidate Matching (spec §160). Compares a candidate's own profile fields against the target job's
/// requirements and narrates factual overlaps/gaps -- explicitly never a hire/reject verdict, per the spec's
/// own guardrail that AI must not automatically make a hiring rejection decision. The recruiter reads this as
/// one input among many (interviews, scorecards, references), not a replacement for human judgment.
/// </summary>
public sealed class GenerateCandidateMatchQueryHandler(IApplicationDbContext dbContext, IHrInsightsAiService aiService)
    : IRequestHandler<GenerateCandidateMatchQuery, Result<HrReportSummaryDto>>
{
    private const string SystemPrompt =
        "You are an HR recruiting assistant. You are given a candidate's profile and a job's requirements. " +
        "Write 3-5 concise, factual sentences describing which requirements the candidate's stated skills/" +
        "licenses/certifications/experience appear to satisfy, and which appear to be gaps. Do NOT give a " +
        "hire/reject recommendation, a numeric fit score, or any verdict -- describe overlaps and gaps only, " +
        "as one input for a human recruiter to weigh alongside interviews and other evidence.";

    public async Task<Result<HrReportSummaryDto>> Handle(GenerateCandidateMatchQuery request, CancellationToken cancellationToken)
    {
        var match = await (
            from a in dbContext.JobApplications.AsNoTracking()
            where a.Id == request.ApplicationId
            join c in dbContext.Candidates.AsNoTracking() on a.CandidateId equals c.Id
            join r in dbContext.RecruitmentRequisitions.AsNoTracking() on a.RequisitionId equals r.Id
            join p in dbContext.Positions.AsNoTracking() on r.PositionId equals p.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            select new
            {
                CandidateName = c.Name.FirstName + " " + c.Name.LastName,
                c.Specialty, c.CurrentJobTitle, c.SkillsSummary, c.LicensesSummary, c.CertificationsSummary,
                JobName = j.Name, j.Description, j.RequiredQualifications, j.RequiredEducation, j.RequiredSkills, j.MinimumExperienceYears,
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (match is null)
            return Result.Failure<HrReportSummaryDto>(Error.NotFound("Application.NotFound", $"Application '{request.ApplicationId}' was not found."));

        var userPrompt = BuildPrompt(
            match.CandidateName, match.Specialty, match.CurrentJobTitle, match.SkillsSummary, match.LicensesSummary, match.CertificationsSummary,
            match.JobName, match.Description, match.RequiredQualifications, match.RequiredEducation, match.RequiredSkills, match.MinimumExperienceYears);

        var generationResult = await aiService.GenerateAsync(SystemPrompt, userPrompt, jsonMode: false, cancellationToken);

        return generationResult.IsFailure
            ? Result.Failure<HrReportSummaryDto>(generationResult.Errors)
            : Result.Success(new HrReportSummaryDto(generationResult.Value));
    }

    private static string BuildPrompt(
        string candidateName, string? specialty, string? currentJobTitle, string? skillsSummary, string? licensesSummary,
        string? certificationsSummary, string jobName, string? jobDescription, string? requiredQualifications,
        string? requiredEducation, string? requiredSkills, int? minimumExperienceYears)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"Candidate: {candidateName}");
        sb.AppendLine($"Specialty: {specialty ?? "N/A"}");
        sb.AppendLine($"Current Job Title: {currentJobTitle ?? "N/A"}");
        sb.AppendLine($"Skills Summary: {skillsSummary ?? "N/A"}");
        sb.AppendLine($"Licenses Summary: {licensesSummary ?? "N/A"}");
        sb.AppendLine($"Certifications Summary: {certificationsSummary ?? "N/A"}");
        sb.AppendLine();
        sb.AppendLine($"Target Job: {jobName}");
        sb.AppendLine($"Job Description: {jobDescription ?? "N/A"}");
        sb.AppendLine($"Required Qualifications: {requiredQualifications ?? "N/A"}");
        sb.AppendLine($"Required Education: {requiredEducation ?? "N/A"}");
        sb.AppendLine($"Required Skills: {requiredSkills ?? "N/A"}");
        sb.AppendLine($"Minimum Experience Years: {(minimumExperienceYears is null ? "N/A" : minimumExperienceYears.ToString())}");

        return sb.ToString();
    }
}
