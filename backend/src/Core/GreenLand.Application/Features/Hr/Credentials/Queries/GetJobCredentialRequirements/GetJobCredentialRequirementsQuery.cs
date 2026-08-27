using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Credentials.Queries.GetJobCredentialRequirements;

public sealed record GetJobCredentialRequirementsQuery(Guid JobId) : IQuery<Result<List<JobCredentialRequirementDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:read";
}

public sealed record JobCredentialRequirementDto(string CredentialCategory);
