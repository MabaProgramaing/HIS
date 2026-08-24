using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.ResumeRequisition;

public sealed record ResumeRequisitionCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:requisitions:write";
}
