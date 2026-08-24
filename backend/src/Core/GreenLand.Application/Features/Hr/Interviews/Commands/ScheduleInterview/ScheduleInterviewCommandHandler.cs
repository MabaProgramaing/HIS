using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Interviews.Commands.ScheduleInterview;

public sealed class ScheduleInterviewCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ScheduleInterviewCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ScheduleInterviewCommand request, CancellationToken cancellationToken)
    {
        var application = await dbContext.JobApplications.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.ApplicationId, cancellationToken);

        if (application is null)
            return Result.Failure<Guid>(Error.Validation("Interview.InvalidApplication", "The specified application does not exist."));

        if (!application.IsActive)
            return Result.Failure<Guid>(Error.Conflict("Interview.ApplicationNotActive", "This application has already reached a terminal stage."));

        foreach (var panelMember in request.PanelMembers)
        {
            var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == panelMember.EmployeeId, cancellationToken);

            if (!employeeExists)
                return Result.Failure<Guid>(Error.Validation("Interview.InvalidPanelMember", $"Employee '{panelMember.EmployeeId}' does not exist."));
        }

        var interview = Interview.Create(
            request.ApplicationId, request.InterviewType, request.ScheduledAt.ToUniversalTime(), request.DurationMinutes, request.Location, request.VideoLink, request.Notes);

        await unitOfWork.Repository<Interview>().AddAsync(interview, cancellationToken);

        var panelRepository = unitOfWork.Repository<InterviewPanelMember>();

        foreach (var panelMember in request.PanelMembers)
        {
            var member = InterviewPanelMember.Create(
                interview.Id, panelMember.EmployeeId, panelMember.IsLead, panelMember.ConflictOfInterestDeclared, panelMember.ConflictOfInterestNotes);

            await panelRepository.AddAsync(member, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(interview.Id);
    }
}
