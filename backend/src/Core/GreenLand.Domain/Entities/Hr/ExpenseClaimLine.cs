using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One expense line on an <see cref="ExpenseClaim"/> (spec §64). Deliberately has no receipt-file field of
/// its own -- Phase 2's <see cref="EmployeeDocument"/> already carries a generic
/// <see cref="EmployeeDocument.RelatedEntityType"/>/<see cref="EmployeeDocument.RelatedEntityId"/> link
/// built exactly for this ("other modules' attachments... reuse this same table"), so a receipt attaches by
/// uploading an <see cref="EmployeeDocument"/> with <c>RelatedEntityType="ExpenseClaimLine"</c> and
/// <c>RelatedEntityId</c> set to this line's id, the same way a signed contract PDF already does -- no
/// second file-storage mechanism or duplicate reference column.
/// </summary>
public sealed class ExpenseClaimLine : AuditableEntity
{
    public Guid ExpenseClaimId { get; private set; }

    public ExpenseCategory Category { get; private set; }

    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = null!;

    public string? Description { get; private set; }

    private ExpenseClaimLine()
    {
    }

    public static ExpenseClaimLine Create(Guid expenseClaimId, ExpenseCategory category, decimal amount, string currency, string? description)
    {
        if (expenseClaimId == Guid.Empty)
            throw new ArgumentException("Expense claim is required.", nameof(expenseClaimId));

        if (amount <= 0)
            throw new ArgumentException("Amount must be greater than zero.", nameof(amount));

        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency is required.", nameof(currency));

        return new ExpenseClaimLine
        {
            ExpenseClaimId = expenseClaimId,
            Category = category,
            Amount = amount,
            Currency = currency.Trim().ToUpperInvariant(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim()
        };
    }

    public void Update(ExpenseCategory category, decimal amount, string currency, string? description)
    {
        if (amount <= 0)
            throw new ArgumentException("Amount must be greater than zero.", nameof(amount));

        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency is required.", nameof(currency));

        Category = category;
        Amount = amount;
        Currency = currency.Trim().ToUpperInvariant();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }
}
