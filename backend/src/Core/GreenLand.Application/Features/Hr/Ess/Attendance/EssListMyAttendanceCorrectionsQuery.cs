using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.DTOs;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Queries.ListAttendanceAdjustmentRequests;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Attendance;

public sealed record EssListMyAttendanceCorrectionsQuery(AttendanceAdjustmentStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<AttendanceAdjustmentRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyAttendanceCorrectionsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyAttendanceCorrectionsQuery, Result<PagedResult<AttendanceAdjustmentRequestDto>>>
{
    public async Task<Result<PagedResult<AttendanceAdjustmentRequestDto>>> Handle(
        EssListMyAttendanceCorrectionsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<AttendanceAdjustmentRequestDto>>(employeeResult.FirstError);

        var query = new ListAttendanceAdjustmentRequestsQuery(
            employeeResult.Value.Id, request.Status, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListAttendanceAdjustmentRequestsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
