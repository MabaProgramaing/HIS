using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.AddDevelopmentActivity;

public sealed class AddDevelopmentActivityCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddDevelopmentActivityCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddDevelopmentActivityCommand request, CancellationToken cancellationToken)
    {
        var plan = await unitOfWork.Repository<CareerDevelopmentPlan>().GetByIdAsync(request.PlanId, cancellationToken);

        if (plan is null)
            return Result.Failure<Guid>(Error.NotFound("CareerDevelopmentPlan.NotFound", $"Career development plan '{request.PlanId}' was not found."));

        if (plan.Status != CareerDevelopmentPlanStatus.Active)
            return Result.Failure<Guid>(Error.Conflict("CareerDevelopmentPlan.NotActive", "Cannot add development activities to a plan that is not active."));

        if (request.TrainingCourseId is not null
            && !await dbContext.TrainingCourses.AsNoTracking().AnyAsync(c => c.Id == request.TrainingCourseId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.NotFound("TrainingCourse.NotFound", $"Training course '{request.TrainingCourseId}' was not found."));
        }

        var activity = DevelopmentActivity.Create(request.PlanId, request.Description, request.TargetDate, request.TrainingCourseId);

        await unitOfWork.Repository<DevelopmentActivity>().AddAsync(activity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(activity.Id);
    }
}
