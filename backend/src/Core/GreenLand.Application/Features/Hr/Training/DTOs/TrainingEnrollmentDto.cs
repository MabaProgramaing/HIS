namespace GreenLand.Application.Features.Hr.Training.DTOs;

public sealed record TrainingEnrollmentDto(
    Guid Id,
    Guid SessionId,
    Guid CourseId,
    string CourseCode,
    string CourseName,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string Status,
    DateTimeOffset EnrolledAt,
    DateOnly? CompletionDate,
    decimal? Score,
    string? CertificateReference,
    string? Notes);
