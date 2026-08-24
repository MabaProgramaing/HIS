using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.CloseDisciplinaryCase;

/// <summary>
/// Independently loads the case's <see cref="DisciplinaryAction"/> children to answer the "any open
/// action?" question <see cref="DisciplinaryCase.Close"/> itself cannot -- it holds no reference to them --
/// mirroring <c>ClosePlanCommandHandler</c>'s <c>hasOpenObjectives</c> precheck exactly.
/// </summary>
public sealed class CloseDisciplinaryCaseCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CloseDisciplinaryCaseCommand, Result>
{
    public async Task<Result> Handle(CloseDisciplinaryCaseCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DisciplinaryCase>();
        var disciplinaryCase = await repository.GetByIdAsync(request.CaseId, cancellationToken);

        if (disciplinaryCase is null)
            return Result.Failure(Error.NotFound("DisciplinaryCase.NotFound", $"Disciplinary case '{request.CaseId}' was not found."));

        if (disciplinaryCase.Status != DisciplinaryCaseStatus.DecisionMade)
            return Result.Failure(Error.Conflict("DisciplinaryCase.NoDecisionRecorded", "Only a case with a recorded decision can be closed."));

        var hasOpenActions = await dbContext.DisciplinaryActions.AsNoTracking()
            .AnyAsync(a => a.CaseId == request.CaseId
                && (a.Status == DisciplinaryActionStatus.Proposed
                    || a.Status == DisciplinaryActionStatus.HrApproved
                    || a.Status == DisciplinaryActionStatus.Appealed), cancellationToken);

        if (hasOpenActions)
            return Result.Failure(Error.Conflict("DisciplinaryCase.OpenActions", "Cannot close a case while an action is still awaiting HR approval, issuance, or appeal resolution."));

        disciplinaryCase.Close(request.ClosureNotes, hasOpenActions, dateTimeProvider.UtcNow);
        repository.Update(disciplinaryCase);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
