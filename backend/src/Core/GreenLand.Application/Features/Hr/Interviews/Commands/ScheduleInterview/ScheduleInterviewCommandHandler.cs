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

        var panelMemberIds = request.PanelMembers.Select(m => m.EmployeeId).ToHashSet();
        var existingEmployeeIds = await dbContext.Employees.AsNoTracking()
            .Where(e => panelMemberIds.Contains(e.Id))
            .Select(e => e.Id)
            .ToHashSetAsync(cancellationToken);

        var missingId = panelMemberIds.FirstOrDefault(id => !existingEmployeeIds.Contains(id));

        if (missingId != Guid.Empty)
            return Result.Failure<Guid>(Error.Validation("Interview.InvalidPanelMember", $"Employee '{missingId}' does not exist."));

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
