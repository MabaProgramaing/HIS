using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Adt.DTOs;

namespace GreenLand.Application.Features.Emr.Adt.Queries;

public sealed record ListWardsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<WardDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:read";
}

public sealed record ListRoomsQuery(Guid WardId) : IQuery<Result<IReadOnlyList<RoomDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:read";
}

public sealed record ListBedsQuery(Guid RoomId) : IQuery<Result<IReadOnlyList<BedDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:read";
}

public sealed record ListAvailableBedsQuery(Guid? WardId = null) : IQuery<Result<IReadOnlyList<AvailableBedDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:read";
}

public sealed record ListAdmissionsForPatientQuery(Guid PatientId) : IQuery<Result<IReadOnlyList<AdmissionDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:read";
}

public sealed record ListActiveAdmissionsQuery(Guid? WardId = null) : IQuery<Result<IReadOnlyList<AdmissionDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:read";
}

public sealed record ListTransfersForAdmissionQuery(Guid AdmissionId) : IQuery<Result<IReadOnlyList<AdmissionTransferDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:adt:read";
}
