using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.LeaveBalances;

/// <summary>
/// The only code path allowed to write a <see cref="LeaveLedgerEntry"/> -- every call also applies the same
/// movement to the matching <see cref="LeaveBalance"/> bucket in the same call, so the ledger and the
/// balance can never drift apart (spec §48: "never calculate balances from one editable number only").
/// A plain static helper rather than a registered DI service, matching this codebase's
/// <c>AttendanceRecalculationRunner</c>/<c>RosterConflictDetector</c> precedent -- every caller already has
/// <see cref="IUnitOfWork"/> injected. Does not call SaveChangesAsync; the calling handler owns that.
/// Negative-balance policy enforcement is the caller's responsibility (guard-then-fail, before calling
/// <see cref="PostAsync"/>) -- this helper has no <see cref="LeavePolicy"/> to check against.
/// </summary>
public static class LeaveLedgerPoster
{
    /// <summary>Fetches the existing balance, or builds (but does not yet add) a fresh one. The caller
    /// must pass <c>IsNew</c> straight through to <see cref="PostAsync"/> -- calling
    /// <see cref="IGenericRepository{T}.AddAsync"/> and then <see cref="IGenericRepository{T}.Update"/> on
    /// the same not-yet-persisted instance makes EF Core emit an UPDATE for a row that was never INSERTed,
    /// which throws <c>DbUpdateConcurrencyException</c> -- the same pattern already fixed once in this
    /// codebase for a brand-new <c>EmployeeCompetency</c>.</summary>
    public static async Task<(LeaveBalance Balance, bool IsNew)> GetOrCreateBalanceAsync(
        IUnitOfWork unitOfWork, Guid employeeId, Guid leaveTypeId, int policyYear, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LeaveBalance>();
        var balance = await repository.FirstOrDefaultAsync(
            new LeaveBalanceByEmployeeTypeYearSpec(employeeId, leaveTypeId, policyYear), cancellationToken);

        if (balance is not null)
            return (balance, false);

        balance = LeaveBalance.Create(employeeId, leaveTypeId, policyYear, openingBalance: 0m);

        return (balance, true);
    }

    /// <summary>The one path that ever creates a <see cref="LeaveLedgerEntryType.OpeningBalance"/> row --
    /// <see cref="LeaveBalance.Apply"/> structurally refuses that type ("Opening balance is only ever set
    /// once, via Create"), so this cannot reuse <see cref="PostAsync"/>. Fails if a balance already exists
    /// for this employee/leave-type/year -- an opening balance is a one-time starting point (typically set
    /// once, when migrating an employee's history into this system), never a repeatable movement.</summary>
    public static async Task<Result<LeaveBalance>> PostOpeningBalanceAsync(
        IUnitOfWork unitOfWork, Guid employeeId, Guid leaveTypeId, int policyYear, decimal openingBalance,
        DateOnly effectiveDate, string? notes, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LeaveBalance>();
        var existing = await repository.FirstOrDefaultAsync(
            new LeaveBalanceByEmployeeTypeYearSpec(employeeId, leaveTypeId, policyYear), cancellationToken);

        if (existing is not null)
        {
            return Result.Failure<LeaveBalance>(Error.Conflict(
                "LeaveBalance.OpeningBalanceAlreadySet",
                $"A leave balance already exists for this employee/leave type/policy year {policyYear} -- an opening balance can only be set once."));
        }

        var balance = LeaveBalance.Create(employeeId, leaveTypeId, policyYear, openingBalance);
        await repository.AddAsync(balance, cancellationToken);

        var entry = LeaveLedgerEntry.Create(
            employeeId, leaveTypeId, policyYear, LeaveLedgerEntryType.OpeningBalance, openingBalance, effectiveDate,
            referenceType: null, referenceId: null, notes);
        await unitOfWork.Repository<LeaveLedgerEntry>().AddAsync(entry, cancellationToken);

        return Result.Success(balance);
    }

    public static async Task PostAsync(
        IUnitOfWork unitOfWork,
        LeaveBalance balance,
        bool isNewBalance,
        LeaveLedgerEntryType entryType,
        decimal amount,
        DateOnly effectiveDate,
        string? referenceType,
        Guid? referenceId,
        string? notes,
        CancellationToken cancellationToken)
    {
        balance.Apply(entryType, amount);

        var repository = unitOfWork.Repository<LeaveBalance>();

        if (isNewBalance)
            await repository.AddAsync(balance, cancellationToken);
        else
            repository.Update(balance);

        var entry = LeaveLedgerEntry.Create(
            balance.EmployeeId, balance.LeaveTypeId, balance.PolicyYear, entryType, amount, effectiveDate, referenceType, referenceId, notes);
        await unitOfWork.Repository<LeaveLedgerEntry>().AddAsync(entry, cancellationToken);
    }
}
