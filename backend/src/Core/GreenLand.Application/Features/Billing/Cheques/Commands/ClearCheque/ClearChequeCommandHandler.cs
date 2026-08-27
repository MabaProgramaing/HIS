using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.ClearCheque;

public sealed class ClearChequeCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<ClearChequeCommand, Result>
{
    public async Task<Result> Handle(ClearChequeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Cheque>();
        var cheque = await repository.GetByIdAsync(request.ChequeId, cancellationToken);

        if (cheque is null)
            return Result.Failure(Error.NotFound("Cheque.NotFound", $"Cheque '{request.ChequeId}' was not found."));

        try
        {
            cheque.Clear();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("Cheque.InvalidTransition", ex.Message));
        }

        repository.Update(cheque);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
