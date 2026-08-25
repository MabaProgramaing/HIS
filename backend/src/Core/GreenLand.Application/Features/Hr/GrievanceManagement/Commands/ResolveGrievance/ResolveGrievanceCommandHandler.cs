using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.ResolveGrievance;

public sealed class ResolveGrievanceCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ResolveGrievanceCommand, Result>
{
    public async Task<Result> Handle(ResolveGrievanceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Grievance>();
        var grievance = await repository.GetByIdAsync(request.GrievanceId, cancellationToken);

        if (grievance is null)
            return Result.Failure(Error.NotFound("Grievance.NotFound", $"Grievance '{request.GrievanceId}' was not found."));

        if (grievance.Status is not (GrievanceStatus.UnderReview or GrievanceStatus.Escalated))
            return Result.Failure(Error.Conflict("Grievance.NotResolvable", "Only a grievance under review or escalated can be resolved."));

        grievance.Resolve(request.Outcome, request.Notes, dateTimeProvider.UtcNow);
        repository.Update(grievance);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
