using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.PutRequisitionOnHold;

public sealed record PutRequisitionOnHoldCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:requisitions:write";
}
