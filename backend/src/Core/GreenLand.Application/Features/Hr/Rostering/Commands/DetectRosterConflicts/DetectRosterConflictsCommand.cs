using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.DetectRosterConflicts;

/// <summary>The Roster Rule Engine's real, synchronously-callable entry point (spec §39-40) -- mirrors the
/// established "real engine, not a fake background job" pattern (Credential Expiry, Attendance
/// Recalculate). Callable on demand while planning a roster, and always run automatically before
/// <c>PublishRosterPeriodCommand</c> is allowed to succeed.</summary>
public sealed record DetectRosterConflictsCommand(Guid RosterPeriodId) : ICommand<Result<int>>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:write";
}
