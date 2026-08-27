using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobDescriptions.DTOs;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Queries.GenerateJobDescriptionDraft;

public sealed record GenerateJobDescriptionDraftQuery(
    Guid JobId,
    string? AdditionalContext = null) : IQuery<Result<JobDescriptionDraftDto>>, IRequirePermission
{
    public string PermissionCode => "hr:job-descriptions:write";
}
