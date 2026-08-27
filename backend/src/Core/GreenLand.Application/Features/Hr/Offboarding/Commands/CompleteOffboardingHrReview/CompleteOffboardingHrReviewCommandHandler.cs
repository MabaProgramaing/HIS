using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteOffboardingHrReview;

public sealed class CompleteOffboardingHrReviewCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CompleteOffboardingHrReviewCommand, Result>
{
    public async Task<Result> Handle(CompleteOffboardingHrReviewCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OffboardingCase>();
        var offboardingCase = await repository.GetByIdAsync(request.CaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.CaseId}' was not found."));

        if (offboardingCase.Status != OffboardingCaseStatus.ManagerAcknowledged)
            return Result.Failure(Error.Conflict("OffboardingCase.NotAcknowledged", "Only a case acknowledged by the manager can complete HR review."));

        offboardingCase.CompleteHrReview();
        repository.Update(offboardingCase);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
