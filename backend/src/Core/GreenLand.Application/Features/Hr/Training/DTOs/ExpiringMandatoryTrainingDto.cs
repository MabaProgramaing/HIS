namespace GreenLand.Application.Features.Hr.Training.DTOs;

public sealed record ExpiringMandatoryTrainingDto(
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    Guid CourseId,
    string CourseCode,
    string CourseName,
    DateOnly LastCompletedDate,
    DateOnly ExpiryDate);
