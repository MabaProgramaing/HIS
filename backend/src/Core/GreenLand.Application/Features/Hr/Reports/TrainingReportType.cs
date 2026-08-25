namespace GreenLand.Application.Features.Hr.Reports;

/// <summary>The Training Reports spec §115 lists.</summary>
public enum TrainingReportType
{
    MandatoryTrainingCompliance = 1,
    CourseCompletion = 2,
    ExpiringTraining = 3,
    MissingTraining = 4,
    TrainingCost = 5,
    EmployeeTrainingHistory = 6
}
