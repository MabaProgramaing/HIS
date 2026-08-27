using System.Text;
using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobDescriptions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Queries.GenerateJobDescriptionDraft;

/// <summary>
/// AI Job Description Assistance (spec §160). Generates a full draft of every
/// <see cref="Commands.CreateJobDescription.CreateJobDescriptionCommand"/> field from the target
/// <see cref="Domain.Entities.Hr.Job"/>'s own data plus optional free-text context the HR user supplies -- the
/// draft is returned for review, never saved directly; the existing create command is the only write path.
/// </summary>
public sealed class GenerateJobDescriptionDraftQueryHandler(IApplicationDbContext dbContext, IHrInsightsAiService aiService)
    : IRequestHandler<GenerateJobDescriptionDraftQuery, Result<JobDescriptionDraftDto>>
{
    private const string SystemPrompt =
        "You are an HR job description writer for a hospital. Given a job's basic information, write a complete, " +
        "professional job description. Respond with ONLY a JSON object with exactly these keys (all string values, " +
        "use null for any field that does not apply): purpose, duties, responsibilities, authorities, " +
        "reportingRelationships, requiredEducation, requiredExperience, requiredSkills, requiredCertifications, " +
        "requiredLicenses, requiredCompetencies, kpis, physicalRequirements, workingConditions, riskExposure. " +
        "\"purpose\" must never be null -- write a one-paragraph statement of the job's purpose.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<JobDescriptionDraftDto>> Handle(GenerateJobDescriptionDraftQuery request, CancellationToken cancellationToken)
    {
        var job = await dbContext.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == request.JobId, cancellationToken);

        if (job is null)
            return Result.Failure<JobDescriptionDraftDto>(Error.NotFound("JobDescription.JobNotFound", "The specified job does not exist."));

        var userPrompt = BuildPrompt(job, request.AdditionalContext);

        var generationResult = await aiService.GenerateAsync(SystemPrompt, userPrompt, jsonMode: true, cancellationToken);

        if (generationResult.IsFailure)
            return Result.Failure<JobDescriptionDraftDto>(generationResult.Errors);

        try
        {
            var draft = JsonSerializer.Deserialize<JobDescriptionDraftDto>(generationResult.Value, JsonOptions);

            if (draft is null || string.IsNullOrWhiteSpace(draft.Purpose))
                return Result.Failure<JobDescriptionDraftDto>(Error.Failure("OpenAi.InvalidResponse", "The AI response did not include a usable draft."));

            return Result.Success(draft);
        }
        catch (JsonException)
        {
            return Result.Failure<JobDescriptionDraftDto>(Error.Failure("OpenAi.InvalidResponse", "The AI response was not valid JSON."));
        }
    }

    private static string BuildPrompt(Domain.Entities.Hr.Job job, string? additionalContext)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"Job Title: {job.Name}");
        if (!string.IsNullOrWhiteSpace(job.JobFunction)) sb.AppendLine($"Job Function: {job.JobFunction}");
        if (!string.IsNullOrWhiteSpace(job.JobCategory)) sb.AppendLine($"Job Category: {job.JobCategory}");
        if (!string.IsNullOrWhiteSpace(job.JobLevel)) sb.AppendLine($"Job Level: {job.JobLevel}");
        if (!string.IsNullOrWhiteSpace(job.CareerLevel)) sb.AppendLine($"Career Level: {job.CareerLevel}");
        if (!string.IsNullOrWhiteSpace(job.Description)) sb.AppendLine($"Existing Description: {job.Description}");
        if (!string.IsNullOrWhiteSpace(job.Responsibilities)) sb.AppendLine($"Existing Responsibilities: {job.Responsibilities}");
        if (!string.IsNullOrWhiteSpace(job.RequiredQualifications)) sb.AppendLine($"Existing Required Qualifications: {job.RequiredQualifications}");
        if (!string.IsNullOrWhiteSpace(job.RequiredEducation)) sb.AppendLine($"Existing Required Education: {job.RequiredEducation}");
        if (job.MinimumExperienceYears is not null) sb.AppendLine($"Minimum Experience Years: {job.MinimumExperienceYears}");
        if (!string.IsNullOrWhiteSpace(job.RequiredSkills)) sb.AppendLine($"Existing Required Skills: {job.RequiredSkills}");
        if (!string.IsNullOrWhiteSpace(job.WorkingConditions)) sb.AppendLine($"Existing Working Conditions: {job.WorkingConditions}");
        if (!string.IsNullOrWhiteSpace(job.PhysicalRequirements)) sb.AppendLine($"Existing Physical Requirements: {job.PhysicalRequirements}");
        sb.AppendLine($"Risk Classification: {job.RiskClassification}");

        if (!string.IsNullOrWhiteSpace(additionalContext))
        {
            sb.AppendLine();
            sb.AppendLine($"Additional context from the HR requester: {additionalContext}");
        }

        return sb.ToString();
    }
}
