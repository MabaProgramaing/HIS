using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.AccessLog;

/// <summary>
/// Who has opened this patient's chart (spec §86).
///
/// The system has always written this trail -- chart views, sensitive-record access and break-glass
/// each land in the audit log -- but nobody inside the EMR could read it, which makes the deterrent
/// value of auditing close to zero. This exposes it patient by patient, under its own permission,
/// and reading it is itself an audited chart access.
/// </summary>
public sealed record GetPatientAccessLogQuery(Guid PatientId, int Limit = 200)
    : IQuery<Result<IReadOnlyList<PatientAccessLogEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:audit:read";
}

public sealed record PatientAccessLogEntryDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string EventType,
    Guid? ActorUserId,
    string? ActorUsername,
    string? ActorName,
    string Result,
    string? IpAddress,
    string? EntityType,
    Guid? EntityId,
    /// <summary>True for break-glass and sensitive-record access -- the entries a privacy officer is actually looking for.</summary>
    bool IsSensitive,
    string? Metadata);

public sealed class GetPatientAccessLogQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPatientAccessLogQuery, Result<IReadOnlyList<PatientAccessLogEntryDto>>>
{
    private static readonly string[] SensitiveEventTypes =
    [
        "emr.patient.sensitive_chart_accessed",
        "emr.patient.break_glass_access_requested",
    ];

    public async Task<Result<IReadOnlyList<PatientAccessLogEntryDto>>> Handle(
        GetPatientAccessLogQuery request, CancellationToken cancellationToken)
    {
        // Materialised before ordering: the SQLite test provider cannot translate ORDER BY over a
        // DateTimeOffset column, and the per-patient trail is bounded by the limit either way.
        var events = await dbContext.AuditEvents.AsNoTracking()
            .Where(auditEvent => auditEvent.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);

        var ordered = events
            .OrderByDescending(auditEvent => auditEvent.OccurredAt)
            .Take(Math.Clamp(request.Limit, 1, 500))
            .ToList();

        var actorIds = ordered
            .Where(auditEvent => auditEvent.ActorUserId is not null)
            .Select(auditEvent => auditEvent.ActorUserId!.Value)
            .Distinct()
            .ToList();

        var names = actorIds.Count == 0
            ? []
            : await dbContext.AppUsers.AsNoTracking()
                .Where(user => actorIds.Contains(user.Id))
                .ToDictionaryAsync(user => user.Id, user => $"{user.Name.FirstName} {user.Name.LastName}".Trim(), cancellationToken);

        var entries = ordered
            .Select(auditEvent => new PatientAccessLogEntryDto(
                auditEvent.Id,
                auditEvent.OccurredAt,
                auditEvent.EventType,
                auditEvent.ActorUserId,
                auditEvent.ActorUsername,
                auditEvent.ActorUserId is { } actorId ? names.GetValueOrDefault(actorId) : null,
                auditEvent.Result,
                auditEvent.IpAddress,
                auditEvent.EntityType,
                auditEvent.EntityId,
                SensitiveEventTypes.Contains(auditEvent.EventType),
                auditEvent.Metadata))
            .ToList();

        return Result.Success<IReadOnlyList<PatientAccessLogEntryDto>>(entries);
    }
}
