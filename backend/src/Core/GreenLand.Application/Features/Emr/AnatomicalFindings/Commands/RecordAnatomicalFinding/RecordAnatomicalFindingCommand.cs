using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.RecordAnatomicalFinding;

public sealed record RecordAnatomicalFindingCommand(
    Guid PatientId,
    Guid AnatomicalStructureId,
    Laterality Laterality,
    FindingCategory FindingCategory,
    string FindingType,
    string Description,
    FindingSeverity Severity,
    FindingVerificationStatus VerificationStatus,
    Guid? EncounterId,
    string? Position,
    string? Surface,
    string? Depth,
    string? ClinicianNotes,
    string? CodeSystem,
    string? Code,
    string? CodeDisplay,
    DateOnly? OnsetDate,
    Guid? FindingTypeItemId = null,
    int? PainScore = null,
    bool? Swelling = null,
    Guid? RangeOfMotionItemId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:anatomical-findings:write";
}
