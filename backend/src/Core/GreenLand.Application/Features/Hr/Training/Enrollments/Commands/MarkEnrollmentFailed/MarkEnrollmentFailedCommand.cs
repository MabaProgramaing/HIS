using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Commands.MarkEnrollmentFailed;

public sealed record MarkEnrollmentFailedCommand(Guid Id, DateOnly CompletionDate, decimal? Score, string? Notes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:training:write";
}
