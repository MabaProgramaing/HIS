using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.ClearCheque;

/// <summary>Marks that the bank has confirmed this cheque settled -- informational only, no GL
/// impact (the GL already reflects it, from issuance or deposit).</summary>
public sealed record ClearChequeCommand(Guid ChequeId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:cheques:write";
}
