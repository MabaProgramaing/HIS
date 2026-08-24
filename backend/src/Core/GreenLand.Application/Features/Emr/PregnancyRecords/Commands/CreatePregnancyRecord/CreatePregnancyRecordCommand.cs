using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.PregnancyRecords.Commands.CreatePregnancyRecord;

public sealed record CreatePregnancyRecordCommand(
    Guid PatientId,
    DateOnly EstimatedDueDate,
    int Gravidity,
    int Parity,
    DateOnly? LastMenstrualPeriodDate,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:pregnancy:write";
}
