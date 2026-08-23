using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.WebAuthn.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.WebAuthn.Queries.ListMyPasskeys;

public sealed class ListMyPasskeysQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<ListMyPasskeysQuery, Result<IReadOnlyCollection<PasskeyDto>>>
{
    public async Task<Result<IReadOnlyCollection<PasskeyDto>>> Handle(ListMyPasskeysQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId!.Value;

        var passkeys = await dbContext.WebAuthnCredentials
            .AsNoTracking()
            .Where(c => c.AppUserId == userId)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new PasskeyDto(c.Id, c.Nickname, c.CreatedAt, c.LastUsedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyCollection<PasskeyDto>>(passkeys);
    }
}
