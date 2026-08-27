using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One <see cref="OrgUnit"/> (department) a <see cref="StaffingPool"/>'s members can actually be floated into (spec §163). Removed via soft-delete like any other <see cref="AuditableEntity"/> -- re-adding a department is just creating a new row, so no separate active/inactive flag is needed here.</summary>
public sealed class StaffingPoolEligibleDepartment : AuditableEntity
{
    public Guid StaffingPoolId { get; private set; }

    public Guid OrgUnitId { get; private set; }

    private StaffingPoolEligibleDepartment()
    {
    }

    public static StaffingPoolEligibleDepartment Create(Guid staffingPoolId, Guid orgUnitId)
    {
        if (staffingPoolId == Guid.Empty)
            throw new ArgumentException("Staffing pool is required.", nameof(staffingPoolId));

        if (orgUnitId == Guid.Empty)
            throw new ArgumentException("Org unit is required.", nameof(orgUnitId));

        return new StaffingPoolEligibleDepartment { StaffingPoolId = staffingPoolId, OrgUnitId = orgUnitId };
    }
}
