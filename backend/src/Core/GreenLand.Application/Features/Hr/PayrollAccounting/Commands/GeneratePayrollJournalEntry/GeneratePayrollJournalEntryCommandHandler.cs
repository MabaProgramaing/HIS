using System.Security.Cryptography;
using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.NumberingSequences;
using GreenLand.Application.Features.Hr.Payslips.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Commands.GeneratePayrollJournalEntry;

public sealed class GeneratePayrollJournalEntryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GeneratePayrollJournalEntryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(GeneratePayrollJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var run = await unitOfWork.Repository<PayrollRun>().GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure<Guid>(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status is not (PayrollRunStatus.Locked or PayrollRunStatus.BankPaymentGenerated or PayrollRunStatus.Posted))
            return Result.Failure<Guid>(Error.Conflict("PayrollRun.NotLocked", "Only a locked, paid, or posted run can be journaled."));

        var alreadyExists = await dbContext.PayrollJournalEntries.AsNoTracking().AnyAsync(e => e.PayrollRunId == run.Id, cancellationToken);

        if (alreadyExists)
            return Result.Failure<Guid>(Error.Conflict("PayrollJournalEntry.AlreadyExists", "A journal entry already exists for this payroll run."));

        var payslips = await unitOfWork.Repository<Payslip>().ListAsync(new PayslipsByRunSpec(run.Id), cancellationToken);
        var lockedPayslips = payslips.Where(p => p.Status == PayslipStatus.Locked).ToList();
        var payslipIds = lockedPayslips.Select(p => p.Id).ToHashSet();

        var lines = await dbContext.PayslipLines.AsNoTracking().Where(l => payslipIds.Contains(l.PayslipId)).ToListAsync(cancellationToken);

        var mappings = await dbContext.PayrollAccountMappings.AsNoTracking().Where(m => m.IsActive).ToListAsync(cancellationToken);

        // Every (account code, debit, credit) triple this entry will actually post, built in memory first --
        // both to compute a deterministic Checksum over the real content (spec §48 financial-controls
        // gap-analysis finding: no way to detect the underlying lines being tampered with after generation)
        // and so the checksum reflects exactly what gets persisted below, not a separately-recomputed pass.
        var journalLineData = new List<(string AccountCode, string AccountName, decimal Debit, decimal Credit, Guid? PayrollComponentId)>();

        var earningGroups = lines.Where(l => l.ComponentType == PayrollComponentType.Earning).GroupBy(l => l.PayrollComponentId);
        var deductionGroups = lines.Where(l => l.ComponentType == PayrollComponentType.Deduction).GroupBy(l => l.PayrollComponentId);

        foreach (var group in earningGroups)
        {
            var total = group.Sum(l => l.Amount);

            if (total == 0)
                continue;

            var (accountCode, accountName) = ResolveAccount(mappings, group.Key, PayrollComponentType.Earning);
            journalLineData.Add((accountCode, accountName, total, 0m, group.Key));
        }

        foreach (var group in deductionGroups)
        {
            var total = group.Sum(l => l.Amount);

            if (total == 0)
                continue;

            var (accountCode, accountName) = ResolveAccount(mappings, group.Key, PayrollComponentType.Deduction);
            journalLineData.Add((accountCode, accountName, 0m, total, group.Key));
        }

        var totalNetPay = lockedPayslips.Sum(p => p.NetPay);

        if (totalNetPay != 0)
            journalLineData.Add(("NET-PAY-PAYABLE", "Net Pay Payable", 0m, totalNetPay, null));

        var generatedBatchNumber = await NumberingSequenceResolver.GenerateNumberAsync(
            unitOfWork, NumberingSequenceType.PayrollJournalBatchNumber, run.FacilityId, "PayrollJournalEntry", "batch number", cancellationToken);

        if (generatedBatchNumber.IsFailure)
            return Result.Failure<Guid>(generatedBatchNumber.FirstError);

        var checksum = ComputeChecksum(run.Id, journalLineData);
        var now = dateTimeProvider.UtcNow;
        var entry = PayrollJournalEntry.Create(run.Id, generatedBatchNumber.Value, checksum, now);
        await unitOfWork.Repository<PayrollJournalEntry>().AddAsync(entry, cancellationToken);

        var lineRepository = unitOfWork.Repository<PayrollJournalLine>();

        foreach (var (accountCode, accountName, debit, credit, payrollComponentId) in journalLineData)
        {
            var journalLine = PayrollJournalLine.Create(entry.Id, accountCode, accountName, debit, credit, null, payrollComponentId);
            await lineRepository.AddAsync(journalLine, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entry.Id);
    }

    /// <summary>SHA-256 over the run id plus every line, sorted by account code so insertion order never
    /// changes the result -- lets a later re-derivation of the same run's lines prove nothing was altered.</summary>
    private static string ComputeChecksum(Guid payrollRunId, List<(string AccountCode, string AccountName, decimal Debit, decimal Credit, Guid? PayrollComponentId)> lines)
    {
        var canonical = new StringBuilder(payrollRunId.ToString());

        foreach (var line in lines.OrderBy(l => l.AccountCode, StringComparer.Ordinal))
            canonical.Append('|').Append(line.AccountCode).Append(':').Append(line.Debit).Append(':').Append(line.Credit);

        var bytes = Encoding.UTF8.GetBytes(canonical.ToString());
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private static (string AccountCode, string AccountName) ResolveAccount(List<PayrollAccountMapping> mappings, Guid? componentId, PayrollComponentType componentType)
    {
        var mapping = (componentId is not null ? mappings.FirstOrDefault(m => m.PayrollComponentId == componentId) : null)
            ?? mappings.FirstOrDefault(m => m.PayrollComponentId == null && m.ComponentType == componentType);

        return mapping is not null
            ? (mapping.AccountCode, mapping.AccountName)
            : ($"UNMAPPED-{componentType.ToString().ToUpperInvariant()}", $"Unmapped {componentType} (no account mapping configured)");
    }
}
