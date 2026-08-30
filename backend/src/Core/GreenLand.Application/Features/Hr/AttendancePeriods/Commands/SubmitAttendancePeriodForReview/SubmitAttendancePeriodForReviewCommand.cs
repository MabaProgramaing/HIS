using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Commands.SubmitAttendancePeriodForReview;

public sealed record SubmitAttendancePeriodForReviewCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:write";
}
