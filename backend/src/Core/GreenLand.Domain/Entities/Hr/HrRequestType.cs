using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §15.3 "Request Type Registry": "HR should maintain domain definitions for request types
/// and their HR validations, data schema, allowed initiators, business effects and required attachments.
/// Generic approval-step design and notification channel design remain outside HR." A real,
/// admin-manageable, bilingual reference-data catalog -- not a hardcoded enum -- mirroring
/// <see cref="LeaveType"/>'s exact shape. Seeded once with the spec's own 14 named categories (see
/// <c>HrRequestTypeSeeder</c>) but editable/extensible from there, since "Other policy-defined HR service
/// requests" is itself one of those 14 categories. Deliberately does not model a dynamic per-type data
/// schema or approval-step definition -- that would be the generic rules/workflow engine this codebase's
/// own precedent (and spec §15.2's "generic approval-step design ... remain outside HR") explicitly avoids;
/// each concrete request type's actual data shape and validations still live on its own real entity/command
/// (<see cref="LeaveRequest"/>, <see cref="AttendanceAdjustmentRequest"/>, ...), this catalog is what names
/// and describes them as a first-class, discoverable list rather than only implicit in code.</summary>
public sealed class HrRequestType : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public HrRequestInitiator AllowedInitiator { get; private set; }

    public bool RequiresAttachment { get; private set; }

    public string? Description { get; private set; }

    public bool IsActive { get; private set; }

    private HrRequestType()
    {
    }

    public static HrRequestType Create(
        string code, string name, HrRequestInitiator allowedInitiator, bool requiresAttachment, string? arabicName = null, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Request type code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Request type name is required.", nameof(name));

        return new HrRequestType
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            AllowedInitiator = allowedInitiator,
            RequiresAttachment = requiresAttachment,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            IsActive = true
        };
    }

    public void Update(string name, HrRequestInitiator allowedInitiator, bool requiresAttachment, string? arabicName, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Request type name is required.", nameof(name));

        Name = name.Trim();
        AllowedInitiator = allowedInitiator;
        RequiresAttachment = requiresAttachment;
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
