namespace GreenLand.Application.Features.Hr.Training.DTOs;

public sealed record TrainingSessionDto(
    Guid Id,
    Guid CourseId,
    string CourseCode,
    string CourseName,
    string DeliveryMode,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Location,
    string? InstructorName,
    int? Capacity,
    decimal? Cost,
    string Status,
    int EnrolledCount,
    DateTimeOffset CreatedAt);
