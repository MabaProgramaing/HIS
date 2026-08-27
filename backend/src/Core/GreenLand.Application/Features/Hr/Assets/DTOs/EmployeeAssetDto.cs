namespace GreenLand.Application.Features.Hr.Assets.DTOs;

public sealed record EmployeeAssetDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string AssetType,
    string? AssetName,
    string? SerialNumber,
    DateOnly IssueDate,
    string Condition,
    DateOnly? ReturnDueDate,
    string Status,
    DateOnly? ReturnDate,
    string? ReturnCondition,
    string? Notes,
    DateTimeOffset CreatedAt);
