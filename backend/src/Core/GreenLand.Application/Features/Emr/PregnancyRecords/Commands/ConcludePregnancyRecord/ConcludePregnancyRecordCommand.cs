using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.PregnancyRecords.Commands.ConcludePregnancyRecord;

public sealed record ConcludePregnancyRecordCommand(Guid Id, PregnancyStatus Status, DateOnly ConcludedDate, string? Outcome)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:pregnancy:write";
}
