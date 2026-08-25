namespace GreenLand.Application.Features.Hr.Training.DTOs;

public sealed record TrainingComplianceRowDto(
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    IReadOnlyList<TrainingComplianceCourseStatusDto> Courses);
