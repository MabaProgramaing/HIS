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

/// <summary>
/// Corrects a recorded administration by superseding it with a new row (spec §32; HIS-205).
///
/// <para>
/// <b>Why this exists.</b> A recorded outcome is never rewritten — <c>EnsurePending()</c> refuses any
/// second outcome, which is right — and <c>CreateCorrection()</c> is the sanctioned alternative. It had
/// <b>no call sites at all</b>, in <c>src</c> or in <c>tests</c>, so a mis-recorded administration had no
/// remedy of any kind: a wrong nurse, a wrong time, or a Given recorded against a dose that was refused
/// stayed in the clinical record permanently. <c>MedicationProfileCompletenessFeature</c> meanwhile walks
/// <c>CorrectsAdministrationId</c> chains with a cycle guard — careful code for a chain nothing could make.
/// </para>
///
/// <para>
/// <b>Who may correct: anyone holding <c>emr:mar:write</c>, not the original nurse only.</b> The error is
/// usually found by somebody else — the next shift, or the nurse who notices it was charted against the
/// wrong patient — and restricting it to the originator would leave a wrong record wrong whenever that
/// person is off shift, which is the harm this task exists to remove. Attribution is not weakened by that:
/// the new row is <c>Scheduled</c> with no <c>AdministeredBy</c>, so whoever records its outcome is
/// recorded as having done so, and the original row is untouched.
/// </para>
///
/// <para>
/// <b>A correction may itself be corrected.</b> The entity documents the chain as transitive and the
/// consumer already resolves it to the root; forbidding it here would contradict both, and would mean a
/// correction that was itself mis-recorded had no remedy — reintroducing exactly this defect one link
/// along. The entity's own rule still applies: a correction whose outcome has not been recorded yet is
/// <c>Scheduled</c>, and a <c>Scheduled</c> row has nothing to correct.
/// </para>
///
/// <para>
/// <b>Two steps, not one, and deliberately.</b> The new row carries no outcome; the corrector records it
/// through <see cref="RecordAdministrationGivenCommand"/> or <see cref="RecordAdministrationNotGivenCommand"/>
/// as for any other slot. That is the entity's stated design — <i>"one way of recording an outcome rather
/// than a second, weaker one"</i> — and <c>CreateCorrection()</c> takes no parameters, so one-call would
/// mean changing an entity this task must not change. The laboratory sibling corrects in one call because a
/// lab correction <i>is</i> the new value; an administration's outcome is a separate clinical act somebody
/// has to perform.
/// </para>
/// </summary>
public sealed record CorrectMedicationAdministrationCommand(Guid AdministrationId)
    : ICommand<Result<Guid>>, IRequirePermission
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
