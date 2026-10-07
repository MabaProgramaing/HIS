using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Who pays a patient's insured share.</summary>
public enum InsurancePayerKind
{
    /// <summary>Government health insurance (e.g. the Ministry of Health scheme).</summary>
    Government,

    /// <summary>A private insurance company.</summary>
    Private,

    /// <summary>UNRWA.</summary>
    Unrwa,

    /// <summary>A charity or non-governmental organisation that covers care.</summary>
    Charity,
}

/// <summary>
/// A third party that pays part of a patient's bill: a government scheme, a private insurer, UNRWA or an
/// NGO. Each payer has its own billing account (<see cref="CustomerId"/>, code <c>INS-{Code}</c>), so the
/// insured shares it owes are ordinary sales invoices on an ordinary receivable.
/// </summary>
public sealed class InsurancePayer : AuditableEntity
{
    public const int MaxCodeLength = 20;
    public const int MaxNameLength = 200;

    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public InsurancePayerKind Kind { get; private set; }

    /// <summary>The payer's billing account; claim batches are invoiced to it.</summary>
    public Guid CustomerId { get; private set; }

    public bool IsActive { get; private set; } = true;

    private InsurancePayer()
    {
    }

    public static InsurancePayer Create(string code, string nameEn, string? nameAr, InsurancePayerKind kind, Guid customerId)
    {
        if (customerId == Guid.Empty)
            throw new ArgumentException("The payer's billing account is required.", nameof(customerId));

        var payer = new InsurancePayer { Code = InsuranceText.Required(code, MaxCodeLength, nameof(code)).ToUpperInvariant(), CustomerId = customerId };
        payer.Update(nameEn, nameAr, kind);
        return payer;
    }

    /// <summary>The code of the billing account opened for a payer.</summary>
    public static string CustomerCodeFor(string code) => $"INS-{code.Trim().ToUpperInvariant()}";

    public void Update(string nameEn, string? nameAr, InsurancePayerKind kind)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));

        NameEn = InsuranceText.Required(nameEn, MaxNameLength, nameof(nameEn));
        NameAr = InsuranceText.Optional(nameAr, MaxNameLength, nameof(nameAr));
        Kind = kind;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}

/// <summary>
/// One of a payer's plans: what share of each kind of service it covers, which kinds need the payer's
/// prior approval, the fixed co-pay the patient pays per visit, and an optional yearly ceiling on what
/// the payer pays for one member.
/// </summary>
public sealed class PayerPlan : AuditableEntity
{
    public const int MaxCodeLength = 30;
    public const int MaxNameLength = 200;

    private readonly List<PayerPlanCoverage> _coverage = [];

    public Guid PayerId { get; private set; }

    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    /// <summary>Fixed amount the patient pays per visit, taken out of what the plan would otherwise pay.</summary>
    public decimal VisitCopay { get; private set; }

    /// <summary>The most the plan pays for one member in a calendar year; null for no ceiling.</summary>
    public decimal? AnnualCap { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>One row per covered service category; a category without a row is not covered.</summary>
    public IReadOnlyCollection<PayerPlanCoverage> Coverage => _coverage.AsReadOnly();

    private PayerPlan()
    {
    }

    public static PayerPlan Create(
        Guid payerId, string code, string nameEn, string? nameAr, decimal visitCopay, decimal? annualCap,
        IEnumerable<CoverageTerms> coverage)
    {
        if (payerId == Guid.Empty)
            throw new ArgumentException("A payer is required.", nameof(payerId));

        var plan = new PayerPlan { PayerId = payerId, Code = InsuranceText.Required(code, MaxCodeLength, nameof(code)).ToUpperInvariant() };
        plan.Update(nameEn, nameAr, visitCopay, annualCap, coverage);
        return plan;
    }

    public void Update(string nameEn, string? nameAr, decimal visitCopay, decimal? annualCap, IEnumerable<CoverageTerms> coverage)
    {
        ArgumentNullException.ThrowIfNull(coverage);

        if (visitCopay < 0)
            throw new ArgumentOutOfRangeException(nameof(visitCopay), "A co-pay cannot be negative.");

        if (annualCap is <= 0)
            throw new ArgumentOutOfRangeException(nameof(annualCap), "An annual ceiling must be positive; leave it empty for none.");

        var terms = coverage.ToList();

        if (terms.GroupBy(t => t.Category).Any(g => g.Count() > 1))
            throw new ArgumentException("A category is listed twice.", nameof(coverage));

        NameEn = InsuranceText.Required(nameEn, MaxNameLength, nameof(nameEn));
        NameAr = InsuranceText.Optional(nameAr, MaxNameLength, nameof(nameAr));
        VisitCopay = decimal.Round(visitCopay, 2);
        AnnualCap = annualCap is { } cap ? decimal.Round(cap, 2) : null;

        // Rows are updated in place, so a category keeps its row (and its key) across edits.
        _coverage.RemoveAll(row => terms.All(t => t.Category != row.Category));

        foreach (var term in terms)
        {
            var row = _coverage.FirstOrDefault(r => r.Category == term.Category);

            if (row is null)
                _coverage.Add(PayerPlanCoverage.Create(Id, term));
            else
                row.Set(term);
        }
    }

    /// <summary>What the plan says about a category; null when it does not cover it.</summary>
    public PayerPlanCoverage? CoverageFor(BillableServiceCategory category) =>
        _coverage.FirstOrDefault(c => c.Category == category);

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}

/// <summary>The terms a plan sets for one service category.</summary>
public sealed record CoverageTerms(BillableServiceCategory Category, decimal CoveragePercent, bool RequiresApproval);

public sealed class PayerPlanCoverage : AuditableEntity
{
    public Guid PlanId { get; private set; }

    public BillableServiceCategory Category { get; private set; }

    /// <summary>The share of the price the plan pays, 0-100.</summary>
    public decimal CoveragePercent { get; private set; }

    /// <summary>The payer pays its share only for charges carrying its prior-approval number.</summary>
    public bool RequiresApproval { get; private set; }

    private PayerPlanCoverage()
    {
    }

    internal static PayerPlanCoverage Create(Guid planId, CoverageTerms terms)
    {
        var row = new PayerPlanCoverage { PlanId = planId };
        row.Set(terms);
        return row;
    }

    internal void Set(CoverageTerms terms)
    {
        if (!Enum.IsDefined(terms.Category))
            throw new ArgumentOutOfRangeException(nameof(terms));

        if (terms.CoveragePercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(terms), "Coverage is a percentage between 0 and 100.");

        Category = terms.Category;
        CoveragePercent = decimal.Round(terms.CoveragePercent, 2);
        RequiresApproval = terms.RequiresApproval;
    }
}

/// <summary>
/// A patient's membership of a plan: the member number the payer knows them by and the dates it is valid.
/// A patient has at most one active policy; replacing it ends the old one, and charges already split under
/// the old one keep it.
/// </summary>
public sealed class PatientInsurance : AuditableEntity
{
    public const int MaxMemberNumberLength = 60;

    public Guid PatientId { get; private set; }

    public Guid PlanId { get; private set; }

    public Guid PayerId { get; private set; }

    /// <summary>The payer's identifier for the member (card / membership number).</summary>
    public string MemberNumber { get; private set; } = null!;

    public DateOnly ValidFrom { get; private set; }

    public DateOnly? ValidTo { get; private set; }

    public bool IsActive { get; private set; } = true;

    private PatientInsurance()
    {
    }

    public static PatientInsurance Create(Guid patientId, PayerPlan plan, string memberNumber, DateOnly validFrom, DateOnly? validTo)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        if (!plan.IsActive)
            throw new InvalidOperationException($"Plan '{plan.Code}' is not active.");

        if (validTo is { } to && to < validFrom)
            throw new ArgumentException("The policy cannot end before it starts.", nameof(validTo));

        return new PatientInsurance
        {
            PatientId = patientId,
            PlanId = plan.Id,
            PayerId = plan.PayerId,
            MemberNumber = InsuranceText.Required(memberNumber, MaxMemberNumberLength, nameof(memberNumber)),
            ValidFrom = validFrom,
            ValidTo = validTo,
        };
    }

    public bool CoversDate(DateOnly date) => IsActive && ValidFrom <= date && (ValidTo is not { } to || date <= to);

    /// <summary>Replaced by another policy or ended at the desk.</summary>
    public void End() => IsActive = false;
}

public enum InsuranceClaimBatchStatus
{
    /// <summary>Being put together; lines can still be added or taken out.</summary>
    Draft,

    /// <summary>Invoiced to the payer and sent; waiting for the payer's answer.</summary>
    Submitted,

    /// <summary>The payer's answer is recorded: what it rejected was credited back on its invoice.</summary>
    Settled,
}

/// <summary>
/// The insured shares owed by one payer for one period, claimed together. Its lines are the patient
/// charges whose insurer share it carries (<see cref="PatientCharge.ClaimBatchId"/>). Submitting raises one
/// sales invoice to the payer; settling records the payer's rejections and credits them back.
/// </summary>
public sealed class InsuranceClaimBatch : AuditableEntity
{
    public const int MaxNumberLength = 40;

    public Guid PayerId { get; private set; }

    public string Number { get; private set; } = null!;

    public DateOnly PeriodFrom { get; private set; }

    public DateOnly PeriodTo { get; private set; }

    public InsuranceClaimBatchStatus Status { get; private set; }

    /// <summary>The insurer shares claimed, frozen at submission.</summary>
    public decimal ClaimedAmount { get; private set; }

    /// <summary>What the payer refused, recorded at settlement.</summary>
    public decimal RejectedAmount { get; private set; }

    public Guid? SalesInvoiceId { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public DateTimeOffset? SettledAt { get; private set; }

    private InsuranceClaimBatch()
    {
    }

    public static InsuranceClaimBatch Open(Guid payerId, string number, DateOnly periodFrom, DateOnly periodTo)
    {
        if (payerId == Guid.Empty)
            throw new ArgumentException("A payer is required.", nameof(payerId));

        if (periodTo < periodFrom)
            throw new ArgumentException("The period cannot end before it starts.", nameof(periodTo));

        return new InsuranceClaimBatch
        {
            PayerId = payerId,
            Number = InsuranceText.Required(number, MaxNumberLength, nameof(number)).ToUpperInvariant(),
            PeriodFrom = periodFrom,
            PeriodTo = periodTo,
            Status = InsuranceClaimBatchStatus.Draft,
        };
    }

    public void Submit(Guid salesInvoiceId, decimal claimedAmount, DateTimeOffset at)
    {
        if (Status != InsuranceClaimBatchStatus.Draft)
            throw new InvalidOperationException($"Only a draft claim can be submitted; this one is {Status}.");

        if (claimedAmount <= 0)
            throw new InvalidOperationException("The claim has nothing to claim.");

        Status = InsuranceClaimBatchStatus.Submitted;
        SalesInvoiceId = salesInvoiceId;
        ClaimedAmount = claimedAmount;
        SubmittedAt = at;
    }

    public void Settle(decimal rejectedAmount, DateTimeOffset at)
    {
        if (Status != InsuranceClaimBatchStatus.Submitted)
            throw new InvalidOperationException($"Only a submitted claim can be settled; this one is {Status}.");

        if (rejectedAmount < 0 || rejectedAmount > ClaimedAmount)
            throw new ArgumentOutOfRangeException(nameof(rejectedAmount), "The rejected amount must be between zero and the amount claimed.");

        Status = InsuranceClaimBatchStatus.Settled;
        RejectedAmount = rejectedAmount;
        SettledAt = at;
    }

    /// <summary>The payer's invoice was cancelled or voided: the claim is a draft again and can be resubmitted.</summary>
    public void Reopen()
    {
        if (Status != InsuranceClaimBatchStatus.Submitted)
            throw new InvalidOperationException($"Only a submitted claim can be reopened; this one is {Status}.");

        Status = InsuranceClaimBatchStatus.Draft;
        SalesInvoiceId = null;
        ClaimedAmount = 0;
        SubmittedAt = null;
    }
}

internal static class InsuranceText
{
    public static string Required(string value, int max, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A value is required.", name);

        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : throw new ArgumentException($"At most {max} characters.", name);
    }

    public static string? Optional(string? value, int max, string name) =>
        string.IsNullOrWhiteSpace(value) ? null : Required(value, max, name);
}
