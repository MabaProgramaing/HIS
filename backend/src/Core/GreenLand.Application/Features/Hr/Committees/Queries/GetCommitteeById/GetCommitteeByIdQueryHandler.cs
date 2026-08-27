using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Committees.Queries.GetCommitteeById;

public sealed class GetCommitteeByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCommitteeByIdQuery, Result<CommitteeDetailDto>>
{
    public async Task<Result<CommitteeDetailDto>> Handle(GetCommitteeByIdQuery request, CancellationToken cancellationToken)
    {
        var committee = await dbContext.Committees.AsNoTracking()
            .Where(c => c.Id == request.Id)
            .Select(c => new CommitteeDto(c.Id, c.Name, c.Description, c.IsActive, c.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        if (committee is null)
            return Result.Failure<CommitteeDetailDto>(Error.NotFound("Committee.NotFound", $"Committee '{request.Id}' was not found."));

        var members = await (
            from m in dbContext.CommitteeMembers.AsNoTracking()
            where m.CommitteeId == request.Id
            join e in dbContext.Employees.AsNoTracking() on m.EmployeeId equals e.Id
            orderby m.CreatedAt
            select new CommitteeMemberDto(m.Id, m.CommitteeId, m.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, m.Role.ToString(), m.IsActive, m.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new CommitteeDetailDto(committee, members));
    }
}
