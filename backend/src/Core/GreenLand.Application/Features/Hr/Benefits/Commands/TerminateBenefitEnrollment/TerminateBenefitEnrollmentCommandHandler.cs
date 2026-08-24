using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.TerminateBenefitEnrollment;

public sealed class TerminateBenefitEnrollmentCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<TerminateBenefitEnrollmentCommand, Result>
{
    public async Task<Result> Handle(TerminateBenefitEnrollmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BenefitEnrollment>();
        var enrollment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (enrollment is null)
            return Result.Failure(Error.NotFound("BenefitEnrollment.NotFound", $"Benefit enrollment '{request.Id}' was not found."));

        if (enrollment.Status != BenefitEnrollmentStatus.Active)
            return Result.Failure(Error.Conflict("BenefitEnrollment.NotActive", "Only an active enrollment can be terminated."));

        if (request.EffectiveTo < enrollment.EffectiveFrom)
            return Result.Failure(Error.Validation("BenefitEnrollment.InvalidEffectiveTo", "Termination date cannot be before the enrollment's effective date."));

        enrollment.Terminate(request.EffectiveTo, request.Reason);

        repository.Update(enrollment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
