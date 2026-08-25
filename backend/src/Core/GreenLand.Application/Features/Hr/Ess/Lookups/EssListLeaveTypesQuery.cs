using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveTypes.DTOs;
using GreenLand.Application.Features.Hr.LeaveTypes.Queries.ListLeaveTypes;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Lookups;

/// <summary>
/// Read-only reference-data lookup composed for ESS forms (submitting a leave request needs the leave
/// type catalog) -- gated by the coarse <c>hr:ess:access</c> permission rather than the admin-facing
/// <c>hr:leave-types:read</c> a plain employee shouldn't need, the same composed-handler pattern every
/// other ESS query in this codebase already uses.
/// </summary>
public sealed record EssListLeaveTypesQuery : IQuery<Result<IReadOnlyList<LeaveTypeDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListLeaveTypesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<EssListLeaveTypesQuery, Result<IReadOnlyList<LeaveTypeDto>>>
{
    public Task<Result<IReadOnlyList<LeaveTypeDto>>> Handle(EssListLeaveTypesQuery request, CancellationToken cancellationToken) =>
        new ListLeaveTypesQueryHandler(dbContext).Handle(new ListLeaveTypesQuery(), cancellationToken);
}
