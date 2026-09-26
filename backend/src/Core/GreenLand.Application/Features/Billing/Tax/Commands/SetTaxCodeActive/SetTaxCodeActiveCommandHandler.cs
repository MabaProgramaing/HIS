using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.Tax.Commands.SetTaxCodeActive;

public sealed class SetTaxCodeActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetTaxCodeActiveCommand, Result>
{
    public async Task<Result> Handle(SetTaxCodeActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<TaxCode>();
        var taxCode = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (taxCode is null)
            return Result.Failure(Error.NotFound("TaxCode.NotFound", $"Tax code '{request.Id}' was not found."));

        if (request.IsActive)
            taxCode.Reactivate();
        else
            taxCode.Deactivate();

        repository.Update(taxCode);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
