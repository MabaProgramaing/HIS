using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Training.Sessions.Commands.CreateSession;

public sealed class CreateSessionCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CreateSessionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSessionCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<TrainingCourse>().GetByIdAsync(request.CourseId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("TrainingCourse.NotFound", $"Training course '{request.CourseId}' was not found."));

        var session = TrainingSession.Create(
            request.CourseId, request.DeliveryMode, request.StartDate, request.EndDate,
            request.Location, request.InstructorName, request.Capacity, request.Cost);

        await unitOfWork.Repository<TrainingSession>().AddAsync(session, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(session.Id);
    }
}
