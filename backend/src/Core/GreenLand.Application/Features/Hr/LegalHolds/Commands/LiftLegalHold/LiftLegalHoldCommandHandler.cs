using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LegalHolds.Commands.LiftLegalHold;

public sealed class LiftLegalHoldCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<LiftLegalHoldCommand, Result>
{
    public async Task<Result> Handle(LiftLegalHoldCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LegalHold>();

        var hold = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (hold is null)
            return Result.Failure(Error.NotFound("LegalHold.NotFound", $"Legal hold '{request.Id}' was not found."));

        if (!hold.IsActive)
            return Result.Failure(Error.Conflict("LegalHold.AlreadyLifted", "This legal hold has already been lifted."));

        hold.Lift(currentUser.UserId ?? Guid.Empty, dateTimeProvider.UtcNow);
        repository.Update(hold);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
