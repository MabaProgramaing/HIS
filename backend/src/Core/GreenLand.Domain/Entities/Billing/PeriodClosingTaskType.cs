namespace GreenLand.Domain.Entities.Billing;

/// <summary>The fixed twelve-step month-end close procedure spec §116 lists, in the order it lists
/// them. Every step but the last is a "go do this and come back" pointer to a screen this codebase
/// already built (Bank Reconciliation, AR/AP Aging &amp; Reconciliation, Depreciation, Accruals,
/// Prepayments, Currency Revaluation, Tax Summary &amp; Reconciliation, Trial Balance); this checklist
/// itself performs none of them, it only tracks that a person did. <see cref="PeriodClose"/> is the
/// exception -- it can only be checked once every other item already is (see
/// <see cref="PeriodClosingChecklist.CompleteItem"/>), and still doesn't perform the close itself;
/// a person does that afterward with the existing Fiscal Period Soft-Close/Close actions.
/// <see cref="InventoryValuation"/> and <see cref="InventoryReconciliation"/> point outside Billing
/// entirely -- Inventory owns both, the same "Billing enforces, Inventory owns the workflow"
/// boundary the Purchasing step already draws.</summary>
public enum PeriodClosingTaskType
{
    BankReconciliation = 1,
    ArReview = 2,
    ApReview = 3,
    InventoryValuation = 4,
    InventoryReconciliation = 5,
    Depreciation = 6,
    Accruals = 7,
    Prepayments = 8,
    FxRevaluation = 9,
    TaxReview = 10,
    TrialBalanceReview = 11,
    PeriodClose = 12
}
