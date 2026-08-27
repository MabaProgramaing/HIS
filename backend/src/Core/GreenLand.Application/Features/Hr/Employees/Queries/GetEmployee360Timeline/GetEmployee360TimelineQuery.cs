using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.DTOs;

namespace GreenLand.Application.Features.Hr.Employees.Queries.GetEmployee360Timeline;

/// <summary>
/// The Employee 360 Timeline (spec §231) -- a flat, date-sorted "everything about this one employee" view
/// composed live from every module that already has real per-employee historical data, the same
/// GetHrCalendarEventsQueryHandler shape (spec §104): independent EF queries per category, merged and sorted
/// in C#, never a denormalized event table. See <see cref="GetEmployee360TimelineQueryHandler"/> for exactly
/// which source table backs each category and which permission gates it.
/// </summary>
public sealed record GetEmployee360TimelineQuery(Guid EmployeeId, DateOnly? FromDate, DateOnly? ToDate)
    : IQuery<Result<IReadOnlyList<Employee360TimelineEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:employees:read";
}
