using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Shared;
using Microsoft.AspNetCore.Identity;

namespace GreenLand.Identity.Auth;

public sealed class PasswordHasher : IPasswordHasher
{
    private readonly Microsoft.AspNetCore.Identity.PasswordHasher<AppUser> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(null!, password);

    public bool Verify(string password, string hash) =>
        _hasher.VerifyHashedPassword(null!, hash, password) != PasswordVerificationResult.Failed;
}
