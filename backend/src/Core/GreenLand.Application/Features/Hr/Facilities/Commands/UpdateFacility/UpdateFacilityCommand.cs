using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Facilities.Commands.UpdateFacility;

public sealed record UpdateFacilityCommand(
    Guid Id,
    string Name,
    FacilityType Type,
    string? ArabicName,
    string? Country,
    string? City,
    string? Address,
    string? TimeZone,
    string? Currency) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:facilities:write";
}
