namespace GreenLand.Application.Features.Shared.AppUsers.DTOs;

public sealed record AppUserDto(
    Guid Id,
    string Username,
    string FirstName,
    string LastName,
    string Email,
    string? PhoneNumber,
    bool IsActive,
    DateTimeOffset CreatedAt,
    IReadOnlyCollection<string> Roles,
    bool IsDeleted,
    DateTimeOffset? DeletedAt);
