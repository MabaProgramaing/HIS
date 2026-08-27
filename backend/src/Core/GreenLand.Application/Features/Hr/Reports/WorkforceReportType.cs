namespace GreenLand.Application.Features.Hr.Reports;

/// <summary>The Workforce Reports spec §108 lists.</summary>
public enum WorkforceReportType
{
    Headcount = 1,
    Fte = 2,
    Vacancies = 3,
    Turnover = 4,
    Retention = 5,
    Absenteeism = 6,
    WorkforceDemand = 7,
    SkillGaps = 8,
    WorkforceCost = 9,
    LaborCostPerDepartment = 10
}
