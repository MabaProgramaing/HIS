using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Facilities.Commands.CreateFacility;

public sealed record CreateFacilityCommand(
    Guid OrganizationId,
    string Code,
    string Name,
    FacilityType Type,
    string? ArabicName,
    string? Country,
    string? City,
    string? Address,
    string? TimeZone,
    string? Currency) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:facilities:write";
}
