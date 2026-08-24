using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PreEmployment.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PreEmployment.Queries.ListPreEmploymentChecks;

public sealed class ListPreEmploymentChecksQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPreEmploymentChecksQuery, Result<List<PreEmploymentCheckDto>>>
{
    public async Task<Result<List<PreEmploymentCheckDto>>> Handle(ListPreEmploymentChecksQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from c in dbContext.PreEmploymentChecks.AsNoTracking()
            where c.ApplicationId == request.ApplicationId
            join e in dbContext.Employees.AsNoTracking() on c.VerifiedByEmployeeId equals e.Id into eGroup
            from e in eGroup.DefaultIfEmpty()
            orderby c.CheckType
            select new PreEmploymentCheckDto(
                c.Id, c.ApplicationId, c.CheckType.ToString(), c.Status.ToString(), c.VerifiedByEmployeeId,
                e == null ? null : e.Name.FirstName + " " + e.Name.LastName, c.VerifiedAt, c.Notes))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
