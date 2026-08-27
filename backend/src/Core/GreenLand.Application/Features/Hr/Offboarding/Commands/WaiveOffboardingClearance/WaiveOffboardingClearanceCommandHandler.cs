using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.WaiveOffboardingClearance;

public sealed class WaiveOffboardingClearanceCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<WaiveOffboardingClearanceCommand, Result>
{
    public async Task<Result> Handle(WaiveOffboardingClearanceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OffboardingClearance>();
        var clearance = await repository.GetByIdAsync(request.ClearanceId, cancellationToken);

        if (clearance is null)
            return Result.Failure(Error.NotFound("OffboardingClearance.NotFound", $"Offboarding clearance '{request.ClearanceId}' was not found."));

        if (clearance.Status != OffboardingClearanceStatus.Pending)
            return Result.Failure(Error.Conflict("OffboardingClearance.NotPending", "Only a pending clearance can be waived."));

        clearance.Waive(request.WaivedBy, request.Reason, dateTimeProvider.UtcNow);
        repository.Update(clearance);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
