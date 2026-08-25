namespace GreenLand.Application.Features.Hr.AccessManagement.DTOs;

public sealed record EmployeeAccessStatusDto(
    Guid EmployeeId,
    Guid? UserId,
    string? Username,
    bool? IsUserActive);
