using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxTransaction;

public sealed class RecordTaxTransactionCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordTaxTransactionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordTaxTransactionCommand request, CancellationToken cancellationToken)
    {
        var built = await TaxLegRecorder.BuildAsync(
            dbContext, dateTimeProvider,
            new TaxLegRecorder.Request(
                request.TaxCodeId, request.Direction, request.TransactionDate, request.TaxableAmount,
                request.FiscalPeriodId, request.TaxAccountId, request.OffsetAccountId, request.Description, request.CompanyId),
            cancellationToken);

        if (built.IsFailure)
            return Result.Failure<Guid>(built.FirstError);

        var (journalEntry, transaction) = built.Value;

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.Repository<TaxTransaction>().AddAsync(transaction, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transaction.Id);
    }
}
