using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterEntries;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Roster;

/// <summary>Unassigned roster entries within a published period -- open for pickup via <c>EssClaimOpenShiftCommand</c> (spec §90 "Open Shifts").</summary>
public sealed record EssListOpenShiftsQuery(Guid RosterPeriodId) : IQuery<Result<List<RosterEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListOpenShiftsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListOpenShiftsQuery, Result<List<RosterEntryDto>>>
{
    public async Task<Result<List<RosterEntryDto>>> Handle(EssListOpenShiftsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<List<RosterEntryDto>>(employeeResult.FirstError);

        var result = await new ListRosterEntriesQueryHandler(dbContext).Handle(new ListRosterEntriesQuery(request.RosterPeriodId), cancellationToken);

        if (result.IsFailure)
            return result;

        var open = result.Value.Where(e => e.EmployeeId == null).ToList();

        return Result.Success(open);
    }
}
