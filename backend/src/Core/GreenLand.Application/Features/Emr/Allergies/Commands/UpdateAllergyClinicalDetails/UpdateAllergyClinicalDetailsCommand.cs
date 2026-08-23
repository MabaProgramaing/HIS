using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Allergies.Commands.UpdateAllergyClinicalDetails;

public sealed record UpdateAllergyClinicalDetailsCommand(
    Guid Id,
    string ReactionDescription,
    AllergySeverity Severity,
    AllergyCriticality Criticality,
    AllergyVerificationStatus VerificationStatus,
    string? Notes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:allergies:write";
}
