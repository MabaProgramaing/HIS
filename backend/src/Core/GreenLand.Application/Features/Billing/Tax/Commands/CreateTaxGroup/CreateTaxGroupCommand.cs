using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Tax.Commands.CreateTaxGroup;

/// <summary>Creates an empty tax group (spec §39 Tax Groups) -- add its member tax codes afterward
/// via <c>AddTaxGroupMemberCommand</c>, in the order they should apply.</summary>
public sealed record CreateTaxGroupCommand(string Code, string Name) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:tax-codes:write";
}
