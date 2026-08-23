using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>Not real hashing -- tests only need Verify to agree with Hash, never real cryptographic strength.</summary>
public sealed class FakePasswordHasher : IPasswordHasher
{
    private const string Prefix = "hashed:";

    public string Hash(string password) => Prefix + password;

    public bool Verify(string password, string hash) => hash == Prefix + password;

    public bool NeedsRehash(string hash) => false;
}
