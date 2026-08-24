using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobDescriptions.DTOs;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Queries.ListAcknowledgements;

public sealed record ListAcknowledgementsQuery(Guid JobDescriptionId) : IQuery<Result<List<JobDescriptionAcknowledgementDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:job-descriptions:read";
}
