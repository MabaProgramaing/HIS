using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Commands.MarkPayrollJournalEntryExported;

public sealed class MarkPayrollJournalEntryExportedCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MarkPayrollJournalEntryExportedCommand, Result>
{
    public async Task<Result> Handle(MarkPayrollJournalEntryExportedCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollJournalEntry>();
        var entry = await repository.GetByIdAsync(request.PayrollJournalEntryId, cancellationToken);

        if (entry is null)
            return Result.Failure(Error.NotFound("PayrollJournalEntry.NotFound", $"Payroll journal entry '{request.PayrollJournalEntryId}' was not found."));

        if (entry.Status != PayrollJournalEntryStatus.Draft)
            return Result.Failure(Error.Conflict("PayrollJournalEntry.NotDraft", "Only a draft journal entry can be marked exported."));

        entry.MarkExported(dateTimeProvider.UtcNow);
        repository.Update(entry);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
