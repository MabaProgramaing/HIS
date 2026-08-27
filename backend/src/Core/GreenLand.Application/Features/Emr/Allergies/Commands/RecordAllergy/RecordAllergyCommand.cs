using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Allergies.Commands.RecordAllergy;

public sealed record RecordAllergyCommand(
    Guid PatientId,
    AllergyCategory Category,
    string? Allergen,
    string? ReactionDescription,
    AllergySeverity Severity,
    AllergyCriticality Criticality,
    AllergyVerificationStatus VerificationStatus,
    DateOnly? OnsetDate,
    string? Notes,
    Guid? AllergenItemId = null,
    Guid? ReactionItemId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:allergies:write";
}
