using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddPastMedicalHistoryEntry;

public sealed record AddPastMedicalHistoryEntryCommand(
    Guid PatientId,
    string? Condition,
    string? CodeSystem,
    string? Code,
    string? CodeDisplay,
    DateOnly? OnsetDate,
    string? Notes,
    Guid? DiagnosisDefinitionId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:history:write";
}
