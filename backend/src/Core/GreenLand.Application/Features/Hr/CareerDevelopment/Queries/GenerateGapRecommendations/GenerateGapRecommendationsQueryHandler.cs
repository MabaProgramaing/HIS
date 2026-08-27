using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;
using GreenLand.Application.Features.Hr.CareerDevelopment.Queries.GetCareerDevelopmentGapAnalysis;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Queries.GenerateGapRecommendations;

/// <summary>
/// AI Training Recommendations / Skills Gap Analysis (spec §160). Composes
/// <see cref="GetCareerDevelopmentGapAnalysisQueryHandler"/> directly (authorization runs once) for the real,
/// already-computed competency gaps, cross-references the active training catalog, and asks the AI to narrate
/// which gaps matter most and which existing courses (if any) would close them -- it is never asked to
/// recommend a real decision about the employee's career (promotion, etc.), only training content.
/// </summary>
public sealed class GenerateGapRecommendationsQueryHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IHrInsightsAiService aiService)
    : IRequestHandler<GenerateGapRecommendationsQuery, Result<HrReportSummaryDto>>
{
    private const string SystemPrompt =
        "You are an HR learning & development advisor for a hospital. Given an employee's competency gaps " +
        "against a target position and the hospital's training course catalog, write a short (3-6 sentence) " +
        "recommendation: prioritize mandatory gaps first, and where a listed course plausibly addresses a gap, " +
        "name it. If no listed course fits a gap, say so plainly rather than inventing a course. Do not " +
        "recommend or imply any promotion, hiring, or compensation decision -- discuss only training content.";

    public async Task<Result<HrReportSummaryDto>> Handle(GenerateGapRecommendationsQuery request, CancellationToken cancellationToken)
    {
        var gapHandler = new GetCareerDevelopmentGapAnalysisQueryHandler(unitOfWork, dbContext);
        var gapResult = await gapHandler.Handle(
            new GetCareerDevelopmentGapAnalysisQuery(request.EmployeeId, request.TargetPositionId), cancellationToken);

        if (gapResult.IsFailure)
            return Result.Failure<HrReportSummaryDto>(gapResult.Errors);

        var gaps = gapResult.Value.Competencies.Where(c => c.IsGap).ToList();

        if (gaps.Count == 0)
            return Result.Success(new HrReportSummaryDto("No competency gaps found -- this employee already meets every mandatory competency for the target position."));

        var employee = await dbContext.Employees.AsNoTracking().FirstAsync(e => e.Id == request.EmployeeId, cancellationToken);
        var position = await dbContext.Positions.AsNoTracking().FirstAsync(p => p.Id == request.TargetPositionId, cancellationToken);
        var job = await dbContext.Jobs.AsNoTracking().FirstAsync(j => j.Id == position.JobId, cancellationToken);

        var courses = await dbContext.TrainingCourses.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Take(50)
            .Select(c => new { c.Name, c.Category, c.Description })
            .ToListAsync(cancellationToken);

        var userPrompt = BuildPrompt(employee.Name.FullName, job.Name, gaps, courses.Select(c => (c.Name, c.Category.ToString(), c.Description)));

        return await GenerateSummaryAsync(userPrompt, cancellationToken);
    }

    private async Task<Result<HrReportSummaryDto>> GenerateSummaryAsync(string userPrompt, CancellationToken cancellationToken)
    {
        var result = await aiService.GenerateAsync(SystemPrompt, userPrompt, jsonMode: false, cancellationToken);

        return result.IsFailure
            ? Result.Failure<HrReportSummaryDto>(result.Errors)
            : Result.Success(new HrReportSummaryDto(result.Value));
    }

    private static string BuildPrompt(
        string employeeName, string targetJobName, IReadOnlyList<CompetencyGapDto> gaps,
        IEnumerable<(string Name, string Category, string? Description)> courses)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"Employee: {employeeName}");
        sb.AppendLine($"Target Position: {targetJobName}");
        sb.AppendLine();
        sb.AppendLine("Competency Gaps:");
        foreach (var gap in gaps)
            sb.AppendLine($"- {gap.CompetencyName} (mandatory: {gap.IsMandatory}, current status: {gap.EmployeeStatus})");

        sb.AppendLine();
        sb.AppendLine("Available Training Courses:");
        foreach (var course in courses)
            sb.AppendLine($"- {course.Name} [{course.Category}]{(string.IsNullOrWhiteSpace(course.Description) ? "" : $": {course.Description}")}");

        return sb.ToString();
    }
}
