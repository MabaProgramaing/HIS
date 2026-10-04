using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxTransaction;

/// <summary>Records the tax portion of a transaction whose taxable base is assumed already posted
/// elsewhere -- posts Dr <paramref name="OffsetAccountId"/>/Cr <paramref name="TaxAccountId"/> for
/// <see cref="TaxDirection.Output"/> (a liability increasing), or the reverse for
/// <see cref="TaxDirection.Input"/> (an asset increasing), for just the tax amount.</summary>
public sealed record RecordTaxTransactionCommand(
    Guid TaxCodeId,
    TaxDirection Direction,
    DateOnly TransactionDate,
    decimal TaxableAmount,
    Guid FiscalPeriodId,
    Guid TaxAccountId,
    Guid OffsetAccountId,
    string? Description,
    Guid? CompanyId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:tax-transactions:write";
}
