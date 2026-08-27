using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteOffboardingClearanceStage;

/// <summary>Independently loads the case's <see cref="OffboardingClearance"/> children to answer the "any
/// pending?" question the case itself cannot -- it holds no reference to them -- mirroring
/// <c>CloseDisciplinaryCaseCommandHandler</c>'s <c>hasOpenActions</c> precheck exactly.</summary>
public sealed class CompleteOffboardingClearanceStageCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CompleteOffboardingClearanceStageCommand, Result>
{
    public async Task<Result> Handle(CompleteOffboardingClearanceStageCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OffboardingCase>();
        var offboardingCase = await repository.GetByIdAsync(request.CaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.CaseId}' was not found."));

        if (offboardingCase.Status != OffboardingCaseStatus.ClearanceInProgress)
            return Result.Failure(Error.Conflict("OffboardingCase.ClearanceNotInProgress", "Only a case with clearance in progress can complete the clearance stage."));

        var hasOpenClearances = await dbContext.OffboardingClearances.AsNoTracking()
            .AnyAsync(c => c.OffboardingCaseId == request.CaseId && c.Status == OffboardingClearanceStatus.Pending, cancellationToken);

        if (hasOpenClearances)
            return Result.Failure(Error.Conflict("OffboardingCase.OpenClearances", "Cannot complete the clearance stage while a clearance area is still pending."));

        offboardingCase.CompleteClearanceStage(hasOpenClearances);
        repository.Update(offboardingCase);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
