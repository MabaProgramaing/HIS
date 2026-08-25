using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Training.Enrollments.Commands.MarkEnrollmentCompleted;

public sealed record MarkEnrollmentCompletedCommand(Guid Id, DateOnly CompletionDate, decimal? Score, string? CertificateReference)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:training:write";
}
