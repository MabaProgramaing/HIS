using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Allergies.Commands.UpdateAllergyClinicalDetails;

public sealed class UpdateAllergyClinicalDetailsCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateAllergyClinicalDetailsCommand, Result>
{
    public async Task<Result> Handle(UpdateAllergyClinicalDetailsCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Allergy>();
        var allergy = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (allergy is null)
            return Result.Failure(Error.NotFound("Allergy.NotFound", $"Allergy '{request.Id}' was not found."));

        allergy.UpdateClinicalDetails(request.ReactionDescription, request.Severity, request.Criticality, request.VerificationStatus, request.Notes);

        repository.Update(allergy);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
