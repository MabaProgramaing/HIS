using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.RecordExitInterview;

public sealed class RecordExitInterviewCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RecordExitInterviewCommand, Result>
{
    public async Task<Result> Handle(RecordExitInterviewCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OffboardingCase>();
        var offboardingCase = await repository.GetByIdAsync(request.CaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.CaseId}' was not found."));

        if (offboardingCase.Status == OffboardingCaseStatus.Closed)
            return Result.Failure(Error.Conflict("OffboardingCase.Closed", "Cannot record an exit interview on a closed case."));

        offboardingCase.RecordExitInterview(
            request.ManagerFeedback, request.WorkEnvironmentFeedback, request.CompensationFeedback, request.CareerFeedback,
            request.RehireRecommended, request.Notes);
        repository.Update(offboardingCase);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
