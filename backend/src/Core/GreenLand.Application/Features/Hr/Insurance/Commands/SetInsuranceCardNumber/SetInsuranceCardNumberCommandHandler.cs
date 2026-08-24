using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.SetInsuranceCardNumber;

public sealed class SetInsuranceCardNumberCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetInsuranceCardNumberCommand, Result>
{
    public async Task<Result> Handle(SetInsuranceCardNumberCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<InsuranceEnrollment>();
        var enrollment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (enrollment is null)
            return Result.Failure(Error.NotFound("InsuranceEnrollment.NotFound", $"Insurance enrollment '{request.Id}' was not found."));

        if (enrollment.Status != InsuranceEnrollmentStatus.Approved)
            return Result.Failure(Error.Conflict("InsuranceEnrollment.NotApproved", "Only an approved enrollment can record a card number."));

        enrollment.SetCardNumber(request.CardNumber);

        repository.Update(enrollment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
