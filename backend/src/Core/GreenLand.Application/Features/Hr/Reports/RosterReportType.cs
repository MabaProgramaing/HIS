namespace GreenLand.Application.Features.Hr.Reports;

/// <summary>The Roster Reports spec §111 lists.</summary>
public enum RosterReportType
{
    StaffCoverage = 1,
    SkillMix = 2,
    Understaffing = 3,
    Overstaffing = 4,
    OpenShifts = 5,
    ShiftSwaps = 6,
    OvertimeRisk = 7,
    RestRuleViolations = 8
}
