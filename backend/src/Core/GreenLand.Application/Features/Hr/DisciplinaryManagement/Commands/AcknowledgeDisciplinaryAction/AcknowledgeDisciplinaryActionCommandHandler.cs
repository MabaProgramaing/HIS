using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.AcknowledgeDisciplinaryAction;

public sealed class AcknowledgeDisciplinaryActionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUser)
    : IRequestHandler<AcknowledgeDisciplinaryActionCommand, Result>
{
    public async Task<Result> Handle(AcknowledgeDisciplinaryActionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DisciplinaryAction>();
        var action = await repository.GetByIdAsync(request.ActionId, cancellationToken);

        if (action is null)
            return Result.Failure(Error.NotFound("DisciplinaryAction.NotFound", $"Disciplinary action '{request.ActionId}' was not found."));

        if (action.IssuedAt is null)
            return Result.Failure(Error.Conflict("DisciplinaryAction.NotIssued", "Only an issued action can be acknowledged by the employee."));

        if (action.AcknowledgedAt is not null)
            return Result.Failure(Error.Conflict("DisciplinaryAction.AlreadyAcknowledged", "This action has already been acknowledged by the employee."));

        // WHO SIGNED: the employee the case is about, read from the case rather than accepted from the
        // request (HIS-189). Nobody else can acknowledge this action, so deriving it makes a wrong
        // signatory unrepresentable instead of merely checkable.
        var signatoryEmployeeId = await dbContext.DisciplinaryCases.AsNoTracking()
            .Where(c => c.Id == action.CaseId)
            .Select(c => c.EmployeeId)
            .FirstOrDefaultAsync(cancellationToken);

        if (signatoryEmployeeId == Guid.Empty)
        {
            return Result.Failure(Error.NotFound(
                "DisciplinaryAction.CaseNotFound",
                "The disciplinary case behind this action was not found, so there is nobody to record as having signed it."));
        }

        // WHO RECORDED IT: the authenticated caller. This route is HR-gated and no self-service surface
        // calls it, so the caller is transcribing a signature rather than giving one -- which is why the
        // two are separate fields rather than one.
        if (currentUser.UserId is not { } recordedByUserId)
        {
            return Result.Failure(Error.Unauthorized(
                "DisciplinaryAction.RecorderUnknown",
                "An acknowledgement must be recorded against an authenticated user."));
        }

        action.AcknowledgeByEmployee(signatoryEmployeeId, recordedByUserId, dateTimeProvider.UtcNow);
        repository.Update(action);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
