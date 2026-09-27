using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxGroupTransaction;

/// <summary>One member's own tax and offset accounts -- different tax codes usually post to
/// different liability/asset accounts (e.g. a federal VAT Payable vs. a local Sales Tax Payable),
/// so unlike the group's shared <see cref="RecordTaxGroupTransactionCommand.OffsetAccountId"/>
/// (the same taxable transaction's own receivable/payable/expense account, common to every member),
/// each member names its own tax account explicitly.</summary>
public sealed record TaxGroupMemberAccount(Guid TaxCodeId, Guid TaxAccountId);

/// <summary>Applies every member of a <see cref="TaxGroup"/> to one taxable amount (spec §39 Multiple
/// Taxes/Compound Taxes), in the group's own member order -- each posts its own independent Journal
/// Entry exactly as <c>RecordTaxTransactionCommand</c> already does for a single code (see
/// <c>TaxLegRecorder</c>'s own remarks for why one entry per member rather than one shared one), all
/// committed together or not at all. A compound member's own taxable base is the original amount plus
/// every earlier member's own tax so far; a non-compound member always uses the original amount.</summary>
public sealed record RecordTaxGroupTransactionCommand(
    Guid TaxGroupId,
    TaxDirection Direction,
    DateOnly TransactionDate,
    decimal TaxableAmount,
    Guid FiscalPeriodId,
    IReadOnlyList<TaxGroupMemberAccount> MemberAccounts,
    Guid OffsetAccountId,
    string? Description,
    Guid? CompanyId = null)
    : ICommand<Result<IReadOnlyList<Guid>>>, IRequirePermission
{
    public string PermissionCode => "billing:tax-transactions:write";
}
