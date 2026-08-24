using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Payslips.Commands.VoidPayslip;

public sealed record VoidPayslipCommand(Guid PayslipId, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:payslips:write";
}
