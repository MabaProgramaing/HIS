using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Allergies.Commands.ChangeAllergyStatus;

public sealed class ChangeAllergyStatusCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<ChangeAllergyStatusCommand, Result>
{
    public async Task<Result> Handle(ChangeAllergyStatusCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Allergy>();
        var allergy = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (allergy is null)
            return Result.Failure(Error.NotFound("Allergy.NotFound", $"Allergy '{request.Id}' was not found."));

        allergy.ChangeStatus(request.Status);

        repository.Update(allergy);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
