using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.SetPettyCashFundActive;

public sealed class SetPettyCashFundActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetPettyCashFundActiveCommand, Result>
{
    public async Task<Result> Handle(SetPettyCashFundActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PettyCashFund>();

        var fund = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (fund is null)
            return Result.Failure(Error.NotFound("PettyCashFund.NotFound", $"Petty cash fund '{request.Id}' was not found."));

        if (request.IsActive)
            fund.Reactivate();
        else
            fund.Deactivate();

        repository.Update(fund);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
