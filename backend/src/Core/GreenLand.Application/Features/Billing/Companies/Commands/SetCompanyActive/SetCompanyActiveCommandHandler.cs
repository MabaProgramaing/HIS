using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Companies.Commands.SetCompanyActive;

public sealed class SetCompanyActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetCompanyActiveCommand, Result>
{
    public async Task<Result> Handle(SetCompanyActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Company>();

        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("Company.NotFound", $"Company '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
