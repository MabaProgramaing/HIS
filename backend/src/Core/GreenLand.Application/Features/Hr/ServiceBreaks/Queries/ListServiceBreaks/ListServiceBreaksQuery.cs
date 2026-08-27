using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceBreaks.DTOs;

namespace GreenLand.Application.Features.Hr.ServiceBreaks.Queries.ListServiceBreaks;

public sealed record ListServiceBreaksQuery(Guid EmployeeId) : IQuery<Result<IReadOnlyList<ServiceBreakDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:service-breaks:read";
}
