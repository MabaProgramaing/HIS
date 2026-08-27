using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.ApproveInsuranceEnrollment;

public sealed class ApproveInsuranceEnrollmentCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApproveInsuranceEnrollmentCommand, Result>
{
    public async Task<Result> Handle(ApproveInsuranceEnrollmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<InsuranceEnrollment>();
        var enrollment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (enrollment is null)
            return Result.Failure(Error.NotFound("InsuranceEnrollment.NotFound", $"Insurance enrollment '{request.Id}' was not found."));

        if (enrollment.Status != InsuranceEnrollmentStatus.PendingApproval)
            return Result.Failure(Error.Conflict("InsuranceEnrollment.NotPendingApproval", "Only a pending enrollment can be approved."));

        var approver = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken);

        if (approver is null)
            return Result.Failure(Error.Validation("InsuranceEnrollment.InvalidApprover", "The specified approver does not exist."));

        if (request.ApproverId == enrollment.EmployeeId)
            return Result.Failure(Error.Forbidden("InsuranceEnrollment.CannotApproveOwnRequest", "You cannot approve your own insurance enrollment."));

        enrollment.Approve($"{approver.Name.FirstName} {approver.Name.LastName}", dateTimeProvider.UtcNow, request.CardNumber);

        repository.Update(enrollment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
