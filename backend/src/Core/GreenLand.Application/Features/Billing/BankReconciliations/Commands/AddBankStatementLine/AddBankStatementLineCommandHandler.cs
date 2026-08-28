using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.AddBankStatementLine;

public sealed class AddBankStatementLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AddBankStatementLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddBankStatementLineCommand request, CancellationToken cancellationToken)
    {
        var reconciliation = await dbContext.BankReconciliations
            .Include(r => r.StatementLines)
            .FirstOrDefaultAsync(r => r.Id == request.BankReconciliationId, cancellationToken);

        if (reconciliation is null)
            return Result.Failure<Guid>(Error.NotFound("BankStatementLine.NotFound", $"Bank reconciliation '{request.BankReconciliationId}' was not found."));

        BankStatementLine line;

        try
        {
            line = reconciliation.AddStatementLine(request.TransactionDate, request.Description, request.Amount, request.ReferenceNumber);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankStatementLine.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("BankStatementLine.Invalid", ex.Message));
        }

        unitOfWork.Repository<BankReconciliation>().Update(reconciliation);

        // EF infers a newly-added child of an already-tracked, pre-existing parent as Modified
        // rather than Added -- see RefundCustomerCreditCommandHandler's identical line.
        dbContext.BankStatementLines.Add(line);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(line.Id);
    }
}
