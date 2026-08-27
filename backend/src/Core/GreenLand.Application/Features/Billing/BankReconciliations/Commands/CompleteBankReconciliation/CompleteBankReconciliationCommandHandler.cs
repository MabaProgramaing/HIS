using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.CompleteBankReconciliation;

public sealed class CompleteBankReconciliationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CompleteBankReconciliationCommand, Result>
{
    public async Task<Result> Handle(CompleteBankReconciliationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BankReconciliation>();

        var reconciliation = await repository.GetByIdAsync(request.BankReconciliationId, cancellationToken);

        if (reconciliation is null)
            return Result.Failure(Error.NotFound("BankReconciliation.NotFound", $"Bank reconciliation '{request.BankReconciliationId}' was not found."));

        try
        {
            reconciliation.Complete();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("BankReconciliation.InvalidTransition", ex.Message));
        }

        repository.Update(reconciliation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
