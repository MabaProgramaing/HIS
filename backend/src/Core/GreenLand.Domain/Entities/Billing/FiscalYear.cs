using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §4. Owns the <see cref="FiscalPeriod"/>s a <see cref="JournalEntry"/> must post into.</summary>
public sealed class FiscalYear : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public FiscalYearStatus Status { get; private set; }

    private FiscalYear()
    {
    }

    public static FiscalYear Create(string code, string name, DateOnly startDate, DateOnly endDate)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Fiscal year code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Fiscal year name is required.", nameof(name));

        if (endDate <= startDate)
            throw new ArgumentException("End date must be after start date.", nameof(endDate));

        return new FiscalYear
        {
            Code = code.Trim(),
            Name = name.Trim(),
            StartDate = startDate,
            EndDate = endDate,
            Status = FiscalYearStatus.Open
        };
    }

    public void Close()
    {
        if (Status != FiscalYearStatus.Open)
            throw new InvalidOperationException($"Cannot close a fiscal year in {Status} status.");

        Status = FiscalYearStatus.Closed;
    }

    public void Lock()
    {
        if (Status != FiscalYearStatus.Closed)
            throw new InvalidOperationException("A fiscal year must be Closed before it can be Locked.");

        Status = FiscalYearStatus.Locked;
    }

    /// <summary>Spec §4: reopening a closed year is a high-privilege, audited action -- the permission
    /// check and audit entry are an application-layer concern; this only enforces the state transition.</summary>
    public void Reopen()
    {
        if (Status != FiscalYearStatus.Closed)
            throw new InvalidOperationException($"Cannot reopen a fiscal year in {Status} status.");

        Status = FiscalYearStatus.Open;
    }
}
