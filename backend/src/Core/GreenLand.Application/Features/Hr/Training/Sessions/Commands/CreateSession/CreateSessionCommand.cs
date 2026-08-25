using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Training.Sessions.Commands.CreateSession;

public sealed record CreateSessionCommand(
    Guid CourseId,
    TrainingDeliveryMode DeliveryMode,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Location,
    string? InstructorName,
    int? Capacity,
    decimal? Cost) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:training:write";
}
