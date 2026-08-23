namespace GreenLand.Application.Features.Shared.WebAuthn.DTOs;

public sealed record PasskeyDto(Guid Id, string Nickname, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt);
