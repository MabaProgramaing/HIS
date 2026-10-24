namespace GreenLand.Application.Features.Shared.Roles.DTOs;

public sealed record RoleDto(
    Guid Id,
    string Name,
    string Description,
    IReadOnlyCollection<string> PermissionCodes,
    bool IsDeleted,
    DateTimeOffset? DeletedAt);
