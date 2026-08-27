using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.AcknowledgeOffboardingCaseByManager;

public sealed class AcknowledgeOffboardingCaseByManagerCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AcknowledgeOffboardingCaseByManagerCommand, Result>
{
    public async Task<Result> Handle(AcknowledgeOffboardingCaseByManagerCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OffboardingCase>();
        var offboardingCase = await repository.GetByIdAsync(request.CaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.CaseId}' was not found."));

        if (offboardingCase.Status != OffboardingCaseStatus.Initiated)
            return Result.Failure(Error.Conflict("OffboardingCase.NotInitiated", "Only an initiated case can receive manager acknowledgement."));

        offboardingCase.AcknowledgeByManager();
        repository.Update(offboardingCase);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
