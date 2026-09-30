using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Tax.Commands.AddTaxGroupMember;

/// <summary>Appends a tax code to a group, after whatever members it already has -- order is
/// add-order, the order <see cref="Domain.Entities.Billing.TaxGroupMember.IsCompound"/> compounding
/// applies in.</summary>
public sealed record AddTaxGroupMemberCommand(Guid TaxGroupId, Guid TaxCodeId, bool IsCompound) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:tax-codes:write";
}
