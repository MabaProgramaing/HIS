using GreenLand.Application.Features.Billing.FixedAssets.Commands.MergeFixedAssets;

namespace GreenLand.Application.Tests.Features.Billing.FixedAssets;

public class MergeFixedAssetsCommandValidatorTests
{
    private readonly MergeFixedAssetsCommandValidator _validator = new();

    private static MergeFixedAssetsCommand Command(IReadOnlyList<Guid> sourceIds) =>
        new(sourceIds, "FA-MERGED", "Merged Asset", null, new DateOnly(2026, 1, 1), 0m, 12, new DateOnly(2026, 1, 1));

    [Fact]
    public void OnlyOneSource_Fails()
    {
        var command = Command([Guid.NewGuid()]);

        Assert.False(_validator.Validate(command).IsValid);
    }

    [Fact]
    public void TwoDistinctSources_Passes()
    {
        var command = Command([Guid.NewGuid(), Guid.NewGuid()]);

        Assert.True(_validator.Validate(command).IsValid);
    }

    [Fact]
    public void SameSourceIdTwice_Fails()
    {
        var id = Guid.NewGuid();
        var command = Command([id, id]);

        Assert.False(_validator.Validate(command).IsValid);
    }
}
