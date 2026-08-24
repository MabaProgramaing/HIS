using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Privileges.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Privileges.Queries.GetPrivilegeRequestById;

public sealed class GetPrivilegeRequestByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPrivilegeRequestByIdQuery, Result<PrivilegeRequestDto>>
{
    public async Task<Result<PrivilegeRequestDto>> Handle(GetPrivilegeRequestByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from r in dbContext.PrivilegeRequests.AsNoTracking()
            where r.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            join p in dbContext.ClinicalPrivileges.AsNoTracking() on r.ClinicalPrivilegeId equals p.Id
            select new PrivilegeRequestDto(
                r.Id, r.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, r.ClinicalPrivilegeId, p.Name, r.PrivilegeType.ToString(),
                r.Justification, r.SupportingEvidence, r.Status.ToString(), r.CurrentApprovalStage == null ? null : r.CurrentApprovalStage.ToString(), r.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<PrivilegeRequestDto>(Error.NotFound("PrivilegeRequest.NotFound", $"Privilege request '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
