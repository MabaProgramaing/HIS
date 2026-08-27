using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterEntries;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Roster;

public sealed record EssListMyRosterEntriesQuery(Guid RosterPeriodId) : IQuery<Result<List<RosterEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyRosterEntriesQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyRosterEntriesQuery, Result<List<RosterEntryDto>>>
{
    public async Task<Result<List<RosterEntryDto>>> Handle(EssListMyRosterEntriesQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<List<RosterEntryDto>>(employeeResult.FirstError);

        var result = await new ListRosterEntriesQueryHandler(dbContext).Handle(new ListRosterEntriesQuery(request.RosterPeriodId), cancellationToken);

        if (result.IsFailure)
            return result;

        var mine = result.Value.Where(e => e.EmployeeId == employeeResult.Value.Id).ToList();

        return Result.Success(mine);
    }
}
