using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Credentials.Queries.GetJobCredentialRequirements;

/// <summary>
/// Real consumer #2 of the Business Rule Engine (spec §101): evaluates every active
/// <see cref="BusinessRuleDefinition"/> in the <c>"Credentialing.RequiredForJob"</c> category against this
/// job's code and collects every <c>"RequireCredentialType"</c> action. A credential "type" in this codebase
/// is the <see cref="CredentialCategory"/> enum -- there is no separate credential-type catalog table to
/// join against, so an action's <c>Value</c> is that enum's name (e.g. <c>"Bls"</c>). No matching rules
/// configured yet is a normal, empty result (unlike the Workflow Engine's <c>Workflow.NotConfigured</c> hard
/// failure) -- credentialing requirements are optional enrichment, not a mandatory approval gate.
/// </summary>
public sealed class GetJobCredentialRequirementsQueryHandler(IApplicationDbContext dbContext, IBusinessRuleEvaluationService businessRuleEvaluationService, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetJobCredentialRequirementsQuery, Result<List<JobCredentialRequirementDto>>>
{
    public const string RuleCategory = "Credentialing.RequiredForJob";

    public async Task<Result<List<JobCredentialRequirementDto>>> Handle(GetJobCredentialRequirementsQuery request, CancellationToken cancellationToken)
    {
        var jobCode = await dbContext.Jobs.AsNoTracking()
            .Where(j => j.Id == request.JobId)
            .Select(j => j.Code)
            .FirstOrDefaultAsync(cancellationToken);

        if (jobCode is null)
            return Result.Failure<List<JobCredentialRequirementDto>>(Error.NotFound("Job.NotFound", $"Job '{request.JobId}' was not found."));

        var context = new Dictionary<string, object?> { ["Job.Code"] = jobCode };
        var asOfDate = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var actions = await businessRuleEvaluationService.EvaluateAsync(RuleCategory, context, asOfDate, cancellationToken);

        var categories = actions
            .Where(a => a.ActionType == "RequireCredentialType")
            .Select(a => a.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(value => Enum.TryParse<CredentialCategory>(value, ignoreCase: true, out _))
            .Select(value => new JobCredentialRequirementDto(value))
            .ToList();

        return Result.Success(categories);
    }
}
