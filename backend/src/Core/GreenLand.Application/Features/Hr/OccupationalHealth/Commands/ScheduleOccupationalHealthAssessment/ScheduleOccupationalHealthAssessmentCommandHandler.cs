using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Commands.ScheduleOccupationalHealthAssessment;

public sealed class ScheduleOccupationalHealthAssessmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ScheduleOccupationalHealthAssessmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ScheduleOccupationalHealthAssessmentCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("OccupationalHealthAssessment.InvalidEmployee", "The specified employee does not exist."));

        var assessment = OccupationalHealthAssessment.Create(
            request.EmployeeId, request.AssessmentType, request.ScheduledDate, request.Notes);

        await unitOfWork.Repository<OccupationalHealthAssessment>().AddAsync(assessment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(assessment.Id);
    }
}
