using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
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

        var now = dateTimeProvider.UtcNow;
        var entry = PayrollJournalEntry.Create(run.Id, now);
        await unitOfWork.Repository<PayrollJournalEntry>().AddAsync(entry, cancellationToken);

        var lineRepository = unitOfWork.Repository<PayrollJournalLine>();

        var earningGroups = lines.Where(l => l.ComponentType == PayrollComponentType.Earning).GroupBy(l => l.PayrollComponentId);
        var deductionGroups = lines.Where(l => l.ComponentType == PayrollComponentType.Deduction).GroupBy(l => l.PayrollComponentId);

        foreach (var group in earningGroups)
        {
            var total = group.Sum(l => l.Amount);

            if (total == 0)
                continue;

            var (accountCode, accountName) = ResolveAccount(mappings, group.Key, PayrollComponentType.Earning);
            var journalLine = PayrollJournalLine.Create(entry.Id, accountCode, accountName, total, 0m, null, group.Key);
            await lineRepository.AddAsync(journalLine, cancellationToken);
        }

        foreach (var group in deductionGroups)
        {
            var total = group.Sum(l => l.Amount);

            if (total == 0)
                continue;

            var (accountCode, accountName) = ResolveAccount(mappings, group.Key, PayrollComponentType.Deduction);
            var journalLine = PayrollJournalLine.Create(entry.Id, accountCode, accountName, 0m, total, null, group.Key);
            await lineRepository.AddAsync(journalLine, cancellationToken);
        }

        var totalNetPay = lockedPayslips.Sum(p => p.NetPay);

        if (totalNetPay != 0)
        {
            var netPayLine = PayrollJournalLine.Create(entry.Id, "NET-PAY-PAYABLE", "Net Pay Payable", 0m, totalNetPay, null, null);
            await lineRepository.AddAsync(netPayLine, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entry.Id);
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
