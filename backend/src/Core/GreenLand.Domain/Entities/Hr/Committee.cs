using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A standing hospital governance committee (spec §207) -- e.g. Credentialing Committee, Medical
/// Executive Committee, HR Committee, Disciplinary Committee. Replaces the single fixed-enum
/// "on behalf of the committee" approver that <see cref="PrivilegeApprovalStage"/> used to stand in for,
/// with a real membership/meeting/decision substrate. This pass wires it into Privileging only
/// (see <see cref="PrivilegeApproval.CommitteeDecisionId"/>); Disciplinary committee use is a future pass.
/// </summary>
public sealed class Committee : AuditableEntity
{
    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    public bool IsActive { get; private set; }

    private Committee()
    {
    }

    public static Committee Create(string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Committee name is required.", nameof(name));

        return new Committee
        {
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            IsActive = true
        };
    }

    public void UpdateDetails(string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Committee name is required.", nameof(name));

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
