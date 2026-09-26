using GreenLand.Application.Common.Messaging;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Adt.Commands.ManageStructure;

public sealed record CreateWardCommand(string Code, string NameEn, string? NameAr, WardCareLevel CareLevel = WardCareLevel.General) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:manage";
}

public sealed record CreateRoomCommand(Guid WardId, string Code, string? NameEn) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:manage";
}

public sealed record CreateBedCommand(Guid RoomId, string Code) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:manage";
}

/// <summary>Maintenance-only bed state changes (OutOfService / back to service). Occupancy is driven by ADT commands, never set here.</summary>
public sealed record SetBedServiceStateCommand(Guid BedId, bool InService) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:adt:manage";
}
