using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.ReviseCompensationChangeRequest;

public sealed class ReviseCompensationChangeRequestCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ReviseCompensationChangeRequestCommand, Result>
{
    public async Task<Result> Handle(ReviseCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CompensationChangeRequest>();
        var changeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (changeRequest is null)
            return Result.Failure(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        if (changeRequest.Status is not (CompensationRequestStatus.Draft or CompensationRequestStatus.ReturnedForModification))
            return Result.Failure(Error.Conflict("CompensationChangeRequest.CannotRevise", "Only a draft or returned-for-modification request can be revised."));

        if (request.ProposedSalary <= changeRequest.CurrentSalary)
            return Result.Failure(Error.Validation("CompensationChangeRequest.ProposedSalaryTooLow", "Proposed salary must be greater than the current salary."));

        changeRequest.Revise(request.ProposedSalary, request.EffectiveDate, request.Justification, request.PerformanceScore, request.DepartmentBudgetAmount);

        repository.Update(changeRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
