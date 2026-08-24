using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.AddRosterEntry;

public sealed record AddRosterEntryCommand(Guid RosterPeriodId, Guid? EmployeeId, Guid ShiftId, DateOnly EntryDate, string? Notes)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:write";
}
