using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class GeneratedLetterTests
{
    [Fact]
    public void Create_Valid_HasNoSignatureYet()
    {
        var letter = CreateValidLetter();

        Assert.Null(letter.SignedBy);
        Assert.Null(letter.SignedAt);
    }

    [Fact]
    public void Sign_SetsSignedByAndSignedAt()
    {
        var letter = CreateValidLetter();

        letter.Sign("Jane Doe", DateTimeOffset.UtcNow);

        Assert.Equal("Jane Doe", letter.SignedBy);
        Assert.NotNull(letter.SignedAt);
    }

    [Fact]
    public void Sign_WithEmptySignedBy_Throws()
    {
        var letter = CreateValidLetter();

        Assert.Throws<ArgumentException>(() => letter.Sign(" ", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Sign_WhenAlreadySigned_Throws()
    {
        var letter = CreateValidLetter();
        letter.Sign("Jane Doe", DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => letter.Sign("Jane Doe", DateTimeOffset.UtcNow));
    }

    private static GeneratedLetter CreateValidLetter() =>
        GeneratedLetter.Create("LTR-00001", Guid.NewGuid(), Guid.NewGuid(), "Dear Jane Doe, ...", "HR Admin");
}
