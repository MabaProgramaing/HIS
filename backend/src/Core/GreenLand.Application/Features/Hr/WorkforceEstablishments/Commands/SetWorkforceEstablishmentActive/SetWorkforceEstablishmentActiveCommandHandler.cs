using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Commands.SetWorkforceEstablishmentActive;

public sealed class SetWorkforceEstablishmentActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetWorkforceEstablishmentActiveCommand, Result>
{
    public async Task<Result> Handle(SetWorkforceEstablishmentActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<WorkforceEstablishment>();

        var establishment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (establishment is null)
            return Result.Failure(Error.NotFound("WorkforceEstablishment.NotFound", $"Workforce establishment '{request.Id}' was not found."));

        if (request.IsActive)
            establishment.Activate();
        else
            establishment.Deactivate();

        repository.Update(establishment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
