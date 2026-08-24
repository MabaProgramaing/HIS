using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Applications.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Applications.Queries.GetApplicationById;

public sealed class GetApplicationByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetApplicationByIdQuery, Result<ApplicationDetailDto>>
{
    public async Task<Result<ApplicationDetailDto>> Handle(GetApplicationByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from a in dbContext.JobApplications.AsNoTracking()
            where a.Id == request.Id
            join c in dbContext.Candidates.AsNoTracking() on a.CandidateId equals c.Id
            join r in dbContext.RecruitmentRequisitions.AsNoTracking() on a.RequisitionId equals r.Id
            select new JobApplicationDto(
                a.Id, a.ApplicationNumber, a.CandidateId, c.Name.FirstName + " " + c.Name.LastName, c.CandidateNumber,
                a.RequisitionId, r.RequisitionNumber, a.Stage.ToString(), a.AppliedAt, a.StageEnteredAt, a.RejectedAt,
                a.RejectionReason, a.HiredEmployeeId, a.IsActive, a.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        if (dto is null)
            return Result.Failure<ApplicationDetailDto>(Error.NotFound("Application.NotFound", $"Application '{request.Id}' was not found."));

        var history = await dbContext.ApplicationStageHistories.AsNoTracking()
            .Where(h => h.ApplicationId == request.Id)
            .OrderBy(h => h.ChangedAt)
            .Select(h => new ApplicationStageHistoryDto(
                h.Id, h.ApplicationId, h.FromStage == null ? null : h.FromStage.ToString(), h.ToStage.ToString(), h.ChangedAt, h.ChangedBy, h.Notes))
            .ToListAsync(cancellationToken);

        return Result.Success(new ApplicationDetailDto(dto, history));
    }
}
