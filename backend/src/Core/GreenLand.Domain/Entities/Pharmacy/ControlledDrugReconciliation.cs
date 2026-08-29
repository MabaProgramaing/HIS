using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A shift or daily controlled-drug count for one product at one location (spec §22).
///
/// The expected closing balance is computed from the register, never typed: opening plus the signed
/// custody events in the period. The counted balance is what the two people at the cupboard actually
/// found. Any difference is a discrepancy, and the record says so rather than quietly adjusting the
/// number to match.
/// </summary>
public sealed class ControlledDrugReconciliation : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid PharmacyLocationId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public DateTimeOffset PeriodStart { get; private set; }

    public DateTimeOffset PeriodEnd { get; private set; }

    /// <summary>Balance carried in, taken from the previous reconciliation or from the register.</summary>
    public decimal OpeningBalance { get; private set; }

    /// <summary>Opening plus the register's signed movements in the period. Computed, never entered.</summary>
    public decimal ExpectedClosingBalance { get; private set; }

    /// <summary>What was physically counted.</summary>
    public decimal CountedClosingBalance { get; private set; }

    public ControlledReconciliationStatus Status { get; private set; }

    public Guid CountedByUserId { get; private set; }

    /// <summary>A controlled count is a two-person event; the witness cannot be the counter (spec §22).</summary>
    public Guid WitnessUserId { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public string? Notes { get; private set; }

    private ControlledDrugReconciliation()
    {
    }

    public static ControlledDrugReconciliation Create(
        string number,
        Guid pharmacyLocationId,
        Guid medicationConceptId,
        Guid medicationProductId,
        DateTimeOffset periodStart,
        DateTimeOffset periodEnd,
        decimal openingBalance,
        decimal expectedClosingBalance,
        decimal countedClosingBalance,
        Guid countedByUserId,
        Guid witnessUserId,
        Guid? stockLotId = null,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("A reconciliation number is required.", nameof(number));

        if (periodEnd <= periodStart)
            throw new ArgumentException("The period must end after it starts.", nameof(periodEnd));

        if (countedClosingBalance < 0)
            throw new ArgumentException("A counted balance cannot be negative.", nameof(countedClosingBalance));

        if (countedByUserId == Guid.Empty)
            throw new ArgumentException("A counting user is required.", nameof(countedByUserId));

        if (witnessUserId == Guid.Empty)
            throw new ArgumentException("A controlled-drug count requires a witness.", nameof(witnessUserId));

        if (witnessUserId == countedByUserId)
            throw new ArgumentException("The witness must be someone other than the person counting.", nameof(witnessUserId));

        return new ControlledDrugReconciliation
        {
            Number = number.Trim(),
            PharmacyLocationId = pharmacyLocationId,
            MedicationConceptId = medicationConceptId,
            MedicationProductId = medicationProductId,
            StockLotId = stockLotId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            OpeningBalance = openingBalance,
            ExpectedClosingBalance = expectedClosingBalance,
            CountedClosingBalance = countedClosingBalance,
            CountedByUserId = countedByUserId,
            WitnessUserId = witnessUserId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = countedClosingBalance == expectedClosingBalance
                ? ControlledReconciliationStatus.Balanced
                : ControlledReconciliationStatus.Discrepant,
        };
    }

    /// <summary>Counted minus expected. Negative is a shortfall, positive a surplus; both matter.</summary>
    public decimal Variance => CountedClosingBalance - ExpectedClosingBalance;

    public bool IsBalanced => Variance == 0;

    /// <summary>
    /// Closes the count. A discrepant reconciliation cannot be closed until its discrepancy has been
    /// resolved -- closing it would bury the variance, which is the one thing the register exists to
    /// prevent (spec §22).
    /// </summary>
    public void Close(DateTimeOffset closedAt, bool discrepancyResolved)
    {
        if (Status is ControlledReconciliationStatus.Closed)
            throw new InvalidOperationException("This reconciliation is already closed.");

        if (!IsBalanced && !discrepancyResolved)
            throw new InvalidOperationException("A discrepant reconciliation cannot be closed until its discrepancy is resolved.");

        Status = ControlledReconciliationStatus.Closed;
        ClosedAt = closedAt;
    }
}
