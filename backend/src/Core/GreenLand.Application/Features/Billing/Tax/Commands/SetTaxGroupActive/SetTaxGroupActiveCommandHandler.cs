using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.Tax.Commands.SetTaxGroupActive;

public sealed class SetTaxGroupActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetTaxGroupActiveCommand, Result>
{
    public async Task<Result> Handle(SetTaxGroupActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<TaxGroup>();
        var group = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (group is null)
            return Result.Failure(Error.NotFound("TaxGroup.NotFound", $"Tax group '{request.Id}' was not found."));

        if (request.IsActive)
            group.Reactivate();
        else
            group.Deactivate();

        repository.Update(group);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
