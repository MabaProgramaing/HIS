namespace GreenLand.Application.Common.Interfaces;

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string hash);

    /// <summary>True if <paramref name="hash"/> was produced by a weaker/older scheme and should be replaced on next successful verify.</summary>
    bool NeedsRehash(string hash);
}
