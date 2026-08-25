using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Commands.EnrollEmployee;

public sealed class EnrollEmployeeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<EnrollEmployeeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(EnrollEmployeeCommand request, CancellationToken cancellationToken)
    {
        var session = await unitOfWork.Repository<TrainingSession>().GetByIdAsync(request.SessionId, cancellationToken);

        if (session is null)
            return Result.Failure<Guid>(Error.NotFound("TrainingSession.NotFound", $"Training session '{request.SessionId}' was not found."));

        if (session.Status != TrainingSessionStatus.Scheduled)
            return Result.Failure<Guid>(Error.Conflict("TrainingSession.NotScheduled", "Employees can only be enrolled into a scheduled session."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        // TrainingEnrollment.Create has no knowledge of the session's capacity -- this precheck is the
        // only place that guards it, so it must run before the entity is ever created.
        if (session.Capacity is not null)
        {
            var enrolledCount = await dbContext.TrainingEnrollments.AsNoTracking()
                .CountAsync(e => e.SessionId == request.SessionId && e.Status == TrainingEnrollmentStatus.Enrolled, cancellationToken);

            if (enrolledCount >= session.Capacity.Value)
                return Result.Failure<Guid>(Error.Conflict("TrainingSession.Full", "This training session has reached its capacity."));
        }

        var enrollment = TrainingEnrollment.Create(request.SessionId, request.EmployeeId, dateTimeProvider.UtcNow);

        await unitOfWork.Repository<TrainingEnrollment>().AddAsync(enrollment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(enrollment.Id);
    }
}
