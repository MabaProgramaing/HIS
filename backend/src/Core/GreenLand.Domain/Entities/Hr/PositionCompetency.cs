using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Links a <see cref="Competency"/> to a <see cref="Position"/> as required (spec §30 "Link competencies to Job, Position, Department, Specialty, Procedure" -- Position chosen as the anchor since it is where Job/OrgUnit/Facility already converge in this build).
/// <see cref="RequiredLevel"/> (spec §31/P1 gap-analysis finding: gap analysis was binary Competent/not, not level-based) is the minimum <see cref="CompetencyLevel"/> the role demands -- compared against <see cref="EmployeeCompetency.AchievedLevel"/> by the career-development gap analysis.</summary>
public sealed class PositionCompetency : AuditableEntity
{
    public Guid PositionId { get; private set; }

    public Guid CompetencyId { get; private set; }

    public bool IsMandatory { get; private set; }

    public CompetencyLevel RequiredLevel { get; private set; }

    private PositionCompetency()
    {
    }

    public static PositionCompetency Create(Guid positionId, Guid competencyId, bool isMandatory, CompetencyLevel requiredLevel)
    {
        if (positionId == Guid.Empty)
            throw new ArgumentException("Position is required.", nameof(positionId));

        if (competencyId == Guid.Empty)
            throw new ArgumentException("Competency is required.", nameof(competencyId));

        return new PositionCompetency
        {
            PositionId = positionId,
            CompetencyId = competencyId,
            IsMandatory = isMandatory,
            RequiredLevel = requiredLevel
        };
    }
}
