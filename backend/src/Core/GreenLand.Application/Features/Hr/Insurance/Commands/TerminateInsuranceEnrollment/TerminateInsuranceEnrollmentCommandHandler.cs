using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.TerminateInsuranceEnrollment;

public sealed class TerminateInsuranceEnrollmentCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<TerminateInsuranceEnrollmentCommand, Result>
{
    public async Task<Result> Handle(TerminateInsuranceEnrollmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<InsuranceEnrollment>();
        var enrollment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (enrollment is null)
            return Result.Failure(Error.NotFound("InsuranceEnrollment.NotFound", $"Insurance enrollment '{request.Id}' was not found."));

        if (enrollment.Status != InsuranceEnrollmentStatus.Approved)
            return Result.Failure(Error.Conflict("InsuranceEnrollment.NotApproved", "Only an approved enrollment can be terminated."));

        if (request.EndDate < enrollment.StartDate)
            return Result.Failure(Error.Validation("InsuranceEnrollment.InvalidEndDate", "End date cannot be before the start date."));

        enrollment.Terminate(request.EndDate, request.Reason);

        repository.Update(enrollment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
