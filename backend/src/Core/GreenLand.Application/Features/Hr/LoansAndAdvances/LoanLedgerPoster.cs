using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances;

/// <summary>
/// The only code path allowed to write a <see cref="LoanLedgerEntry"/>, mirroring
/// <c>LeaveBalances.LeaveLedgerPoster</c>. Unlike leave, a loan carries its own running
/// <see cref="EmployeeLoan.Balance"/> directly (no separate balance-bucket entity to fetch-or-create),
/// so posting is a single call: the caller mutates the loan itself (<see cref="EmployeeLoan.Disburse"/>/
/// <see cref="EmployeeLoan.ApplyInstallment"/>) and this just records that movement as an immutable row.
/// Does not call SaveChangesAsync; the calling handler owns that.
/// </summary>
public static class LoanLedgerPoster
{
    public static async Task PostAsync(
        IUnitOfWork unitOfWork,
        EmployeeLoan loan,
        LoanLedgerEntryType entryType,
        decimal amount,
        DateOnly effectiveDate,
        string? referenceType,
        Guid? referenceId,
        string? notes,
        CancellationToken cancellationToken)
    {
        var entry = LoanLedgerEntry.Create(loan.EmployeeId, loan.Id, entryType, amount, effectiveDate, referenceType, referenceId, notes);
        await unitOfWork.Repository<LoanLedgerEntry>().AddAsync(entry, cancellationToken);
    }
}
