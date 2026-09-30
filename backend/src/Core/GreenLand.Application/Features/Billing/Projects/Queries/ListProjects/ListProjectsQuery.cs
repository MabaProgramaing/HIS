using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Projects.DTOs;

namespace GreenLand.Application.Features.Billing.Projects.Queries.ListProjects;

public sealed record ListProjectsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<ProjectDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:projects:read";
}
