using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.CancelBenefitEnrollment;

public sealed class CancelBenefitEnrollmentCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CancelBenefitEnrollmentCommand, Result>
{
    public async Task<Result> Handle(CancelBenefitEnrollmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BenefitEnrollment>();
        var enrollment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (enrollment is null)
            return Result.Failure(Error.NotFound("BenefitEnrollment.NotFound", $"Benefit enrollment '{request.Id}' was not found."));

        if (enrollment.Status != BenefitEnrollmentStatus.Active)
            return Result.Failure(Error.Conflict("BenefitEnrollment.NotActive", "Only an active enrollment can be cancelled."));

        enrollment.Cancel(request.Reason);

        repository.Update(enrollment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
