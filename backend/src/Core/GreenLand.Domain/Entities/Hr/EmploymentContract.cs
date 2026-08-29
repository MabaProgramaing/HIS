using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One version of an employee's employment contract (spec §19). Renewal/Amendment/Replacement create a
/// new row (<see cref="Version"/> incremented, <see cref="SupersedesContractId"/> pointing at the prior
/// row) rather than overwriting terms in place -- the prior row is only flipped to
/// <see cref="ContractStatus.Superseded"/> once the new version is activated, so there is never a gap
/// where neither version is authoritative.
/// </summary>
public sealed class EmploymentContract : AuditableEntity
{
    public string ContractNumber { get; private set; } = null!;

    public Guid EmployeeId { get; private set; }

    public Guid PositionId { get; private set; }

    public ContractType ContractType { get; private set; }

    public int Version { get; private set; }

    public Guid? SupersedesContractId { get; private set; }

    public ContractRevisionType? RevisionType { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public int? ProbationMonths { get; private set; }

    public int? NoticePeriodDays { get; private set; }

    public decimal? BaseSalary { get; private set; }

    public decimal? AllowancesTotal { get; private set; }

    public decimal? WorkHoursPerWeek { get; private set; }

    /// <summary>The 3-letter ISO 4217 currency <see cref="BaseSalary"/> is denominated in (spec §17 "Currency
    /// and pay frequency"). Nullable -- a contract with no explicit override falls back to its <see cref="Facility"/>'s
    /// own default currency wherever the salary is actually used (e.g. payroll calculation).</summary>
    public string? Currency { get; private set; }

    /// <summary>Set only when this contract's <see cref="BaseSalary"/> is band/step-driven (spec §59) --
    /// null for a contract whose salary was negotiated/entered directly, e.g. at initial hire before any
    /// <see cref="SalaryStep"/> catalog exists for the role.</summary>
    public Guid? SalaryStepId { get; private set; }

    public string? Clauses { get; private set; }

    public ContractStatus Status { get; private set; }

    public DateTimeOffset? EmployeeSignedAt { get; private set; }

    public string? EmployeeSignedBy { get; private set; }

    public DateTimeOffset? HrSignedAt { get; private set; }

    public string? HrSignedBy { get; private set; }

    public DateOnly? TerminationDate { get; private set; }

    public string? TerminationReason { get; private set; }

    private EmploymentContract()
    {
    }

    public static EmploymentContract Create(
        string contractNumber,
        Guid employeeId,
        Guid positionId,
        ContractType contractType,
        DateOnly startDate,
        DateOnly? endDate,
        int? probationMonths,
        int? noticePeriodDays,
        decimal? baseSalary,
        decimal? allowancesTotal,
        decimal? workHoursPerWeek,
        string? clauses,
        int version = 1,
        Guid? supersedesContractId = null,
        ContractRevisionType? revisionType = null,
        Guid? salaryStepId = null,
        string? currency = null)
    {
        if (string.IsNullOrWhiteSpace(contractNumber))
            throw new ArgumentException("Contract number is required.", nameof(contractNumber));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (positionId == Guid.Empty)
            throw new ArgumentException("Position is required.", nameof(positionId));

        if (endDate is not null && endDate < startDate)
            throw new ArgumentException("End date cannot be before the start date.", nameof(endDate));

        if (!string.IsNullOrWhiteSpace(currency) && currency.Trim().Length != 3)
            throw new ArgumentException("Currency must be a 3-letter ISO 4217 code.", nameof(currency));

        return new EmploymentContract
        {
            ContractNumber = contractNumber.Trim().ToUpperInvariant(),
            EmployeeId = employeeId,
            PositionId = positionId,
            ContractType = contractType,
            Version = version,
            SupersedesContractId = supersedesContractId,
            RevisionType = revisionType,
            StartDate = startDate,
            EndDate = endDate,
            ProbationMonths = probationMonths,
            NoticePeriodDays = noticePeriodDays,
            BaseSalary = baseSalary,
            AllowancesTotal = allowancesTotal,
            WorkHoursPerWeek = workHoursPerWeek,
            SalaryStepId = salaryStepId,
            Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant(),
            Clauses = string.IsNullOrWhiteSpace(clauses) ? null : clauses.Trim(),
            Status = ContractStatus.Draft
        };
    }

    public void UpdateDraftTerms(
        ContractType contractType,
        DateOnly startDate,
        DateOnly? endDate,
        int? probationMonths,
        int? noticePeriodDays,
        decimal? baseSalary,
        decimal? allowancesTotal,
        decimal? workHoursPerWeek,
        string? clauses,
        string? currency = null)
    {
        if (Status != ContractStatus.Draft)
            throw new InvalidOperationException("Only a draft contract's terms can be edited directly.");

        if (endDate is not null && endDate < startDate)
            throw new ArgumentException("End date cannot be before the start date.", nameof(endDate));

        if (!string.IsNullOrWhiteSpace(currency) && currency.Trim().Length != 3)
            throw new ArgumentException("Currency must be a 3-letter ISO 4217 code.", nameof(currency));

        ContractType = contractType;
        StartDate = startDate;
        EndDate = endDate;
        ProbationMonths = probationMonths;
        NoticePeriodDays = noticePeriodDays;
        BaseSalary = baseSalary;
        AllowancesTotal = allowancesTotal;
        WorkHoursPerWeek = workHoursPerWeek;
        Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant();
        Clauses = string.IsNullOrWhiteSpace(clauses) ? null : clauses.Trim();
    }

    /// <summary>A contract can still be activated straight from <see cref="ContractStatus.Draft"/> with
    /// no signature requirement, exactly as before -- but one that went through
    /// <see cref="SendForSignature"/> must actually have both signatures recorded first (P1
    /// gap-analysis finding: signing previously had no real effect on activation either way).</summary>
    public void Activate()
    {
        if (Status is not (ContractStatus.Draft or ContractStatus.PendingSignature))
            throw new InvalidOperationException("Only a draft or pending-signature contract can be activated.");

        if (Status == ContractStatus.PendingSignature && (EmployeeSignedAt is null || HrSignedAt is null))
            throw new InvalidOperationException("Both the employee and HR must sign before this contract can be activated.");

        Status = ContractStatus.Active;
    }

    /// <summary>Moves a draft out for signature (P1 gap-analysis finding) -- optional; a contract that
    /// never calls this can still be activated directly from <see cref="ContractStatus.Draft"/>.</summary>
    public void SendForSignature()
    {
        if (Status != ContractStatus.Draft)
            throw new InvalidOperationException("Only a draft contract can be sent for signature.");

        Status = ContractStatus.PendingSignature;
    }

    public void Suspend()
    {
        if (Status != ContractStatus.Active)
            throw new InvalidOperationException("Only an active contract can be suspended.");

        Status = ContractStatus.Suspended;
    }

    public void Reactivate()
    {
        if (Status != ContractStatus.Suspended)
            throw new InvalidOperationException("Only a suspended contract can be reactivated.");

        Status = ContractStatus.Active;
    }

    public void Extend(DateOnly newEndDate)
    {
        if (Status != ContractStatus.Active)
            throw new InvalidOperationException("Only an active contract can be extended.");

        if (EndDate is null)
            throw new InvalidOperationException("A contract with no end date does not need extending.");

        if (newEndDate <= EndDate)
            throw new ArgumentException("The new end date must be after the current end date.", nameof(newEndDate));

        EndDate = newEndDate;
    }

    public void Terminate(DateOnly terminationDate, string? reason)
    {
        if (Status is not (ContractStatus.Active or ContractStatus.Suspended))
            throw new InvalidOperationException("Only an active or suspended contract can be terminated.");

        if (terminationDate < StartDate)
            throw new ArgumentException("Termination date cannot be before the contract's start date.", nameof(terminationDate));

        Status = ContractStatus.Terminated;
        TerminationDate = terminationDate;
        TerminationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public void MarkExpired()
    {
        if (Status != ContractStatus.Active)
            throw new InvalidOperationException("Only an active contract can be marked expired.");

        Status = ContractStatus.Expired;
    }

    public void MarkSuperseded()
    {
        if (Status is not (ContractStatus.Draft or ContractStatus.PendingSignature or ContractStatus.Active or ContractStatus.Suspended))
            throw new InvalidOperationException("Only a draft, pending-signature, active, or suspended contract can be superseded.");

        Status = ContractStatus.Superseded;
    }

    public void SignByEmployee(string signedBy, DateTimeOffset signedAt)
    {
        if (Status != ContractStatus.PendingSignature)
            throw new InvalidOperationException("Only a contract pending signature can be signed.");

        if (string.IsNullOrWhiteSpace(signedBy))
            throw new ArgumentException("Signed-by is required.", nameof(signedBy));

        EmployeeSignedBy = signedBy.Trim();
        EmployeeSignedAt = signedAt;
    }

    public void SignByHr(string signedBy, DateTimeOffset signedAt)
    {
        if (Status != ContractStatus.PendingSignature)
            throw new InvalidOperationException("Only a contract pending signature can be signed.");

        if (string.IsNullOrWhiteSpace(signedBy))
            throw new ArgumentException("Signed-by is required.", nameof(signedBy));

        HrSignedBy = signedBy.Trim();
        HrSignedAt = signedAt;
    }
}
