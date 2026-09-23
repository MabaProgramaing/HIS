using GreenLand.Application.Features.Billing.BankReconciliations.DTOs;
using GreenLand.Application.Features.Billing.Tax.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.DTOs;

/// <summary>Spec §115 Financial Reconciliation Center: one dashboard combining every reconciliation
/// this codebase already builds individually. <see cref="Bank"/> is null for a caller who lacks
/// <c>billing:bank-reconciliations:read</c> -- each section is only shown to someone who could open
/// the records behind it, the same rule the Alerts dashboard already follows. Inventory difference
/// (spec §115's own sixth bullet) has no section here at all: Inventory owns that reconciliation
/// entirely, the same "Billing enforces, Inventory owns the workflow" boundary the Period Closing
/// Checklist's own Inventory tasks already draw.</summary>
public sealed record ReconciliationCenterDto(
    ArReconciliationDto Ar,
    ApReconciliationDto Ap,
    TaxReconciliationDto Tax,
    FixedAssetReconciliationDto FixedAsset,
    BankUnreconciledSummaryDto? Bank);
