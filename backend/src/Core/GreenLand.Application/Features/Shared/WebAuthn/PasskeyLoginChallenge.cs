namespace GreenLand.Application.Features.Shared.WebAuthn;

/// <summary>Cached between BeginPasskeyLogin and CompletePasskeyLogin -- ties the assertion options (with their challenge) to the specific user whose credentials were offered.</summary>
public sealed record PasskeyLoginChallenge(Guid UserId, string OptionsJson);
