using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Allergies.Commands.ChangeAllergyStatus;

public sealed record ChangeAllergyStatusCommand(Guid Id, AllergyStatus Status) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:allergies:write";
}
