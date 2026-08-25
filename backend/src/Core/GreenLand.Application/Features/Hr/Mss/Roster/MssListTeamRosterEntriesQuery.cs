using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterEntries;
using MediatR;

namespace GreenLand.Application.Features.Hr.Mss.Roster;

public sealed record MssListTeamRosterEntriesQuery(Guid RosterPeriodId) : IQuery<Result<List<RosterEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListTeamRosterEntriesQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListTeamRosterEntriesQuery, Result<List<RosterEntryDto>>>
{
    public async Task<Result<List<RosterEntryDto>>> Handle(MssListTeamRosterEntriesQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<List<RosterEntryDto>>(teamResult.FirstError);

        var result = await new ListRosterEntriesQueryHandler(dbContext).Handle(new ListRosterEntriesQuery(request.RosterPeriodId), cancellationToken);

        if (result.IsFailure)
            return result;

        var team = result.Value.Where(e => e.EmployeeId is not null && teamResult.Value.Includes(e.EmployeeId.Value)).ToList();

        return Result.Success(team);
    }
}
