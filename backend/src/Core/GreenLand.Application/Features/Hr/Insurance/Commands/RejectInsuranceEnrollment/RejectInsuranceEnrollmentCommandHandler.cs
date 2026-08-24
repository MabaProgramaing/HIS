using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.RejectInsuranceEnrollment;

public sealed class RejectInsuranceEnrollmentCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<RejectInsuranceEnrollmentCommand, Result>
{
    public async Task<Result> Handle(RejectInsuranceEnrollmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<InsuranceEnrollment>();
        var enrollment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (enrollment is null)
            return Result.Failure(Error.NotFound("InsuranceEnrollment.NotFound", $"Insurance enrollment '{request.Id}' was not found."));

        if (enrollment.Status != InsuranceEnrollmentStatus.PendingApproval)
            return Result.Failure(Error.Conflict("InsuranceEnrollment.NotPendingApproval", "Only a pending enrollment can be rejected."));

        enrollment.Reject(request.Reason);

        repository.Update(enrollment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
