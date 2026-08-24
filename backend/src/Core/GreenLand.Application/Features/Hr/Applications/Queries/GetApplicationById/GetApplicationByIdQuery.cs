using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Applications.DTOs;

namespace GreenLand.Application.Features.Hr.Applications.Queries.GetApplicationById;

public sealed record ApplicationDetailDto(JobApplicationDto Application, List<ApplicationStageHistoryDto> StageHistory);

public sealed record GetApplicationByIdQuery(Guid Id) : IQuery<Result<ApplicationDetailDto>>, IRequirePermission
{
    public string PermissionCode => "hr:applications:read";
}
