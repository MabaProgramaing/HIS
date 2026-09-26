using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.UnmatchBankStatementLine;

public sealed class UnmatchBankStatementLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<UnmatchBankStatementLineCommand, Result>
{
    public async Task<Result> Handle(UnmatchBankStatementLineCommand request, CancellationToken cancellationToken)
    {
        var reconciliation = await dbContext.BankReconciliations
            .Include(r => r.StatementLines).ThenInclude(l => l.Matches)
            .FirstOrDefaultAsync(r => r.Id == request.BankReconciliationId, cancellationToken);

        if (reconciliation is null)
            return Result.Failure(Error.NotFound("BankStatementLine.NotFound", $"Bank reconciliation '{request.BankReconciliationId}' was not found."));

        try
        {
            reconciliation.UnmatchLine(request.StatementLineId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("BankStatementLine.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.NotFound("BankStatementLine.LineNotFound", ex.Message));
        }

        unitOfWork.Repository<BankReconciliation>().Update(reconciliation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
