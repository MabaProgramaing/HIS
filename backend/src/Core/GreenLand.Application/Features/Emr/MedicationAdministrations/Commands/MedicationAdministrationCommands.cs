using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.MedicationAdministrations.Commands;

/// <summary>Schedules one eMAR slot for an active medication order; name/dose/route snapshot from the order (spec §32).</summary>
public sealed record ScheduleMedicationAdministrationCommand(
    Guid MedicationOrderId, DateTimeOffset ScheduledAt) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:mar:write";
}

public sealed record RecordAdministrationGivenCommand(
    Guid AdministrationId, string? Notes = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:mar:write";
}

public sealed record RecordAdministrationNotGivenCommand(
    Guid AdministrationId,
    MedicationAdministrationStatus Status,
    string? Reason = null,
    Guid? ReasonItemId = null,
    string? Notes = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:mar:write";
}
