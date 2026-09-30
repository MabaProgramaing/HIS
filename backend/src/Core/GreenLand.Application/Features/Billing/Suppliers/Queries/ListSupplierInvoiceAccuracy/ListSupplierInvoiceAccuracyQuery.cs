using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Suppliers.Queries.ListSupplierInvoiceAccuracy;

/// <param name="AccuracyPercent">Clean matches over every invoice that had a goods receipt to match against;
/// null when the supplier has none, because 0% and "no data" are different things.</param>
public sealed record SupplierInvoiceAccuracyDto(
    Guid SupplierId, string SupplierCode, string SupplierName,
    int InvoicesConsidered, int Linked, int CleanMatches, int Overridden, int OpenVariances, decimal? AccuracyPercent);

/// <summary>Spec §123 Supplier Performance -- Invoice Accuracy: how often what a supplier bills agrees with what they delivered.</summary>
public sealed record ListSupplierInvoiceAccuracyQuery : IQuery<Result<IReadOnlyList<SupplierInvoiceAccuracyDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:suppliers:read";
}
