namespace GreenLand.Application.Features.Hr.Benefits.DTOs;

public sealed record EmployeeDependentDto(
    Guid Id, Guid EmployeeId, string FullName, string Relationship, DateOnly? DateOfBirth, string? NationalId, bool IsActive);
