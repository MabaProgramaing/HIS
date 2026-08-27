using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class SurveyAnswerTests
{
    [Fact]
    public void Create_WithNeitherTextNorRating_Throws()
    {
        Assert.Throws<ArgumentException>(() => SurveyAnswer.Create(Guid.NewGuid(), Guid.NewGuid(), null, null));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Create_WithRatingOutOfRange_Throws(int rating)
    {
        Assert.Throws<ArgumentException>(() => SurveyAnswer.Create(Guid.NewGuid(), Guid.NewGuid(), null, rating));
    }

    [Fact]
    public void Create_WithValidRating_Succeeds()
    {
        var answer = SurveyAnswer.Create(Guid.NewGuid(), Guid.NewGuid(), null, 4);

        Assert.Equal(4, answer.AnswerRating);
        Assert.Null(answer.AnswerText);
    }

    [Fact]
    public void Create_WithFreeText_Succeeds()
    {
        var answer = SurveyAnswer.Create(Guid.NewGuid(), Guid.NewGuid(), "Great place to work", null);

        Assert.Equal("Great place to work", answer.AnswerText);
        Assert.Null(answer.AnswerRating);
    }
}
