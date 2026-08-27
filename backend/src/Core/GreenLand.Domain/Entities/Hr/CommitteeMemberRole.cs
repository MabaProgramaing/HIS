namespace GreenLand.Domain.Entities.Hr;

/// <summary>A <see cref="CommitteeMember"/>'s role on their <see cref="Committee"/> (spec §207).</summary>
public enum CommitteeMemberRole
{
    Chair = 1,
    Member = 2,
    Secretary = 3
}
