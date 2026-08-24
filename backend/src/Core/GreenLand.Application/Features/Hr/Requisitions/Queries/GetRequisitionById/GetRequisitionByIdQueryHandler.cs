using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Requisitions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Requisitions.Queries.GetRequisitionById;

public sealed class GetRequisitionByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetRequisitionByIdQuery, Result<RequisitionDto>>
{
    public async Task<Result<RequisitionDto>> Handle(GetRequisitionByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from r in dbContext.RecruitmentRequisitions.AsNoTracking()
            where r.Id == request.Id
            join p in dbContext.Positions.AsNoTracking() on r.PositionId equals p.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id
            join ou in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals ou.Id
            join hm in dbContext.Employees.AsNoTracking() on r.HiringManagerId equals hm.Id
            join rec in dbContext.Employees.AsNoTracking() on r.RecruiterId equals rec.Id into recGroup
            from rec in recGroup.DefaultIfEmpty()
            join re in dbContext.Employees.AsNoTracking() on r.ReplacementEmployeeId equals re.Id into reGroup
            from re in reGroup.DefaultIfEmpty()
            select new RequisitionDto(
                r.Id, r.RequisitionNumber, r.PositionId, p.Code, p.JobId, j.Name, p.OrgUnitId, ou.Name,
                r.RequisitionType.ToString(), r.ReplacementEmployeeId, re == null ? null : re.Name.FirstName + " " + re.Name.LastName,
                r.VacancyCount, r.FilledCount, r.Justification, r.Budget, r.ExpectedSalaryMin, r.ExpectedSalaryMax,
                r.HiringManagerId, hm.Name.FirstName + " " + hm.Name.LastName, r.RecruiterId,
                rec == null ? null : rec.Name.FirstName + " " + rec.Name.LastName, r.Priority.ToString(),
                r.RequiredHireDate, r.RecruitmentChannel.ToString(), r.Status.ToString(),
                r.CurrentApprovalStage == null ? null : r.CurrentApprovalStage.ToString(), r.PublishedAt, r.ClosedAt, r.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<RequisitionDto>(Error.NotFound("Requisition.NotFound", $"Requisition '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
