using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<AppUser> AppUsers { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<Role> Roles { get; }

    DbSet<Permission> Permissions { get; }

    DbSet<AuditEvent> AuditEvents { get; }

    DbSet<MfaRecoveryCode> MfaRecoveryCodes { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
