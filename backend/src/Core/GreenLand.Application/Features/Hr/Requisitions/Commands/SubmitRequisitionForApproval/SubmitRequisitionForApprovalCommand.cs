using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.SubmitRequisitionForApproval;

public sealed record SubmitRequisitionForApprovalCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:requisitions:write";
}
