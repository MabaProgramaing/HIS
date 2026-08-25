using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §4. The unit a <see cref="JournalEntry"/> posts into; a Closed/Locked period rejects
/// new postings (spec §116-117) -- <see cref="CanAcceptPostings"/> is the single source of truth for
/// that gate so the posting engine never re-derives it from the raw status.</summary>
public sealed class FiscalPeriod : AuditableEntity
{
    public Guid FiscalYearId { get; private set; }

    public string Name { get; private set; } = null!;

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public FiscalPeriodStatus Status { get; private set; }

    public bool CanAcceptPostings => Status == FiscalPeriodStatus.Open;

    private FiscalPeriod()
    {
    }

    public static FiscalPeriod Create(Guid fiscalYearId, string name, DateOnly startDate, DateOnly endDate)
    {
        if (fiscalYearId == Guid.Empty)
            throw new ArgumentException("Fiscal year is required.", nameof(fiscalYearId));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Fiscal period name is required.", nameof(name));

        if (endDate <= startDate)
            throw new ArgumentException("End date must be after start date.", nameof(endDate));

        return new FiscalPeriod
        {
            FiscalYearId = fiscalYearId,
            Name = name.Trim(),
            StartDate = startDate,
            EndDate = endDate,
            Status = FiscalPeriodStatus.Open
        };
    }

    public void SoftClose()
    {
        if (Status != FiscalPeriodStatus.Open)
            throw new InvalidOperationException($"Cannot soft-close a fiscal period in {Status} status.");

        Status = FiscalPeriodStatus.SoftClosed;
    }

    public void Close()
    {
        if (Status is not (FiscalPeriodStatus.Open or FiscalPeriodStatus.SoftClosed))
            throw new InvalidOperationException($"Cannot close a fiscal period in {Status} status.");

        Status = FiscalPeriodStatus.Closed;
    }

    public void Lock()
    {
        if (Status != FiscalPeriodStatus.Closed)
            throw new InvalidOperationException("A fiscal period must be Closed before it can be Locked.");

        Status = FiscalPeriodStatus.Locked;
    }

    /// <summary>Spec §4: reopening a closed period is a high-privilege, audited action -- the permission
    /// check and audit entry are an application-layer concern; this only enforces the state transition.</summary>
    public void Reopen()
    {
        if (Status != FiscalPeriodStatus.Closed)
            throw new InvalidOperationException($"Cannot reopen a fiscal period in {Status} status.");

        Status = FiscalPeriodStatus.Open;
    }
}
