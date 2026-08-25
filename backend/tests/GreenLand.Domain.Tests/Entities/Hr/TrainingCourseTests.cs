using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class TrainingCourseTests
{
    [Fact]
    public void Create_WithNegativeDuration_Throws()
    {
        Assert.Throws<ArgumentException>(() => TrainingCourse.Create(
            "BLS", "Basic Life Support", TrainingCategory.Clinical, null, -1, true, 24, null, null, null, null));
    }

    [Fact]
    public void Create_WithZeroValidityMonths_Throws()
    {
        Assert.Throws<ArgumentException>(() => TrainingCourse.Create(
            "BLS", "Basic Life Support", TrainingCategory.Clinical, null, 4, true, 0, null, null, null, null));
    }

    [Fact]
    public void Create_Valid_IsActiveByDefault()
    {
        var course = CreateValidCourse();

        Assert.True(course.IsActive);
        Assert.Equal("BLS", course.Code);
    }

    [Fact]
    public void Deactivate_Activate_Roundtrips()
    {
        var course = CreateValidCourse();

        course.Deactivate();
        Assert.False(course.IsActive);

        course.Activate();
        Assert.True(course.IsActive);
    }

    [Fact]
    public void Update_WithZeroValidityMonths_Throws()
    {
        var course = CreateValidCourse();

        Assert.Throws<ArgumentException>(() => course.Update(
            "Basic Life Support", TrainingCategory.Clinical, null, 4, true, 0, null, null, null, null));
    }

    private static TrainingCourse CreateValidCourse() => TrainingCourse.Create(
        "bls", "Basic Life Support", TrainingCategory.Clinical, "Annual BLS recertification", 4, true, 12, null, null, null, null);
}
