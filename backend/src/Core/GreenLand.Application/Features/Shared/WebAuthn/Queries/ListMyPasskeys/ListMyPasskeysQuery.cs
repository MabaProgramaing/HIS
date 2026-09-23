using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.WebAuthn.DTOs;

namespace GreenLand.Application.Features.Shared.WebAuthn.Queries.ListMyPasskeys;

/// <summary>No IRequirePermission: lists the caller's own passkeys, not gated behind an admin permission.</summary>
public sealed record ListMyPasskeysQuery : IQuery<Result<IReadOnlyCollection<PasskeyDto>>>, ISelfScopedRequest;
