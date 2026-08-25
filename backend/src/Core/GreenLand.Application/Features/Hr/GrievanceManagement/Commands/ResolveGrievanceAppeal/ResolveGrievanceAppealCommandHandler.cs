using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.ResolveGrievanceAppeal;

public sealed class ResolveGrievanceAppealCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ResolveGrievanceAppealCommand, Result>
{
    public async Task<Result> Handle(ResolveGrievanceAppealCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Grievance>();
        var grievance = await repository.GetByIdAsync(request.GrievanceId, cancellationToken);

        if (grievance is null)
            return Result.Failure(Error.NotFound("Grievance.NotFound", $"Grievance '{request.GrievanceId}' was not found."));

        if (!grievance.IsAppealed)
            return Result.Failure(Error.Conflict("Grievance.NoAppeal", "No appeal has been filed for this grievance."));

        if (grievance.AppealResolvedAt is not null)
            return Result.Failure(Error.Conflict("Grievance.AppealAlreadyResolved", "This grievance's appeal has already been resolved."));

        grievance.ResolveAppeal(request.Outcome, dateTimeProvider.UtcNow);
        repository.Update(grievance);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
