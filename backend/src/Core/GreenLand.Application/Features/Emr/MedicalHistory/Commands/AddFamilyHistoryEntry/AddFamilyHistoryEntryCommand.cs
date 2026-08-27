using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddFamilyHistoryEntry;

public sealed record AddFamilyHistoryEntryCommand(
    Guid PatientId,
    string? Relationship,
    string? Condition,
    string? CodeSystem,
    string? Code,
    string? CodeDisplay,
    int? AgeOfOnset,
    string? Notes,
    Guid? RelationshipItemId = null,
    Guid? DiagnosisDefinitionId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:history:write";
}
