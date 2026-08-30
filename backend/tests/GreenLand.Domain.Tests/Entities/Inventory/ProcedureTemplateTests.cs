using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class ProcedureTemplateTests
{
    private static readonly Guid ItemId = Guid.NewGuid();
    private static readonly Guid UomId = Guid.NewGuid();

    private static ProcedureTemplate CreateTemplate() =>
        ProcedureTemplate.Create("APPEND", "Appendectomy");

    /// <summary>Adds a version with one line and publishes it.</summary>
    private static ProcedureTemplateVersion PublishedVersion(ProcedureTemplate template, DateOnly effectiveDate, Guid? itemId = null)
    {
        var version = template.AddVersion(effectiveDate);
        version.AddLine(itemId ?? ItemId, 2m, UomId);
        template.PublishVersion(version.VersionNumber);

        return version;
    }

    [Fact]
    public void Create_BlankProcedureCode_Throws()
    {
        Assert.Throws<ArgumentException>(() => ProcedureTemplate.Create("   ", "Appendectomy"));
    }

    [Fact]
    public void AddVersion_NumbersSequentially()
    {
        var template = CreateTemplate();

        PublishedVersion(template, new DateOnly(2026, 1, 1));
        var second = template.AddVersion(new DateOnly(2026, 6, 1));

        Assert.Equal(2, second.VersionNumber);
    }

    [Fact]
    public void AddVersion_WhileADraftExists_Throws()
    {
        var template = CreateTemplate();
        template.AddVersion(new DateOnly(2026, 1, 1));

        // Two concurrent drafts would make "the next version" ambiguous.
        Assert.Throws<InvalidOperationException>(() => template.AddVersion(new DateOnly(2026, 2, 1)));
    }

    [Fact]
    public void PublishVersion_WithNoLines_Throws()
    {
        var template = CreateTemplate();
        var version = template.AddVersion(new DateOnly(2026, 1, 1));

        Assert.Throws<InvalidOperationException>(() => template.PublishVersion(version.VersionNumber));
    }

    [Fact]
    public void PublishVersion_SupersedesThePrevious()
    {
        var template = CreateTemplate();
        var first = PublishedVersion(template, new DateOnly(2026, 1, 1));
        var second = PublishedVersion(template, new DateOnly(2026, 6, 1));

        Assert.Equal(ProcedureTemplateVersionStatus.Superseded, first.Status);
        Assert.Equal(ProcedureTemplateVersionStatus.Published, second.Status);
        Assert.Equal(second.VersionNumber, template.CurrentVersion!.VersionNumber);
    }

    [Fact]
    public void AddLine_ToAPublishedVersion_Throws()
    {
        var template = CreateTemplate();
        var version = PublishedVersion(template, new DateOnly(2026, 1, 1));

        // History is only intact if a published protocol cannot be edited afterwards.
        Assert.Throws<InvalidOperationException>(() => version.AddLine(Guid.NewGuid(), 1m, UomId));
    }

    [Fact]
    public void AddLine_SameItemTwice_Throws()
    {
        var template = CreateTemplate();
        var version = template.AddVersion(new DateOnly(2026, 1, 1));
        version.AddLine(ItemId, 2m, UomId);

        Assert.Throws<InvalidOperationException>(() => version.AddLine(ItemId, 3m, UomId));
    }

    [Fact]
    public void AddLine_StandardQuantityAboveTheMaximum_Throws()
    {
        var template = CreateTemplate();
        var version = template.AddVersion(new DateOnly(2026, 1, 1));

        Assert.Throws<ArgumentException>(() =>
            version.AddLine(ItemId, 10m, UomId, maximumQuantity: 5m));
    }

    [Fact]
    public void AddLine_StandardQuantityBelowTheMinimum_Throws()
    {
        var template = CreateTemplate();
        var version = template.AddVersion(new DateOnly(2026, 1, 1));

        Assert.Throws<ArgumentException>(() =>
            version.AddLine(ItemId, 1m, UomId, minimumQuantity: 5m));
    }

    [Fact]
    public void AddLine_MinimumAboveMaximum_Throws()
    {
        var template = CreateTemplate();
        var version = template.AddVersion(new DateOnly(2026, 1, 1));

        Assert.Throws<ArgumentException>(() =>
            version.AddLine(ItemId, 4m, UomId, minimumQuantity: 6m, maximumQuantity: 2m));
    }

    [Fact]
    public void VersionInForceOn_ResolvesTheProtocolActiveAtThatDate()
    {
        var template = CreateTemplate();
        var first = PublishedVersion(template, new DateOnly(2026, 1, 1));
        var second = PublishedVersion(template, new DateOnly(2026, 6, 1));

        // A case in March ran under the January protocol, not today's.
        Assert.Equal(first.VersionNumber, template.VersionInForceOn(new DateOnly(2026, 3, 15))!.VersionNumber);
        Assert.Equal(second.VersionNumber, template.VersionInForceOn(new DateOnly(2026, 8, 1))!.VersionNumber);
    }

    [Fact]
    public void VersionInForceOn_BeforeAnyVersion_IsNull()
    {
        var template = CreateTemplate();
        PublishedVersion(template, new DateOnly(2026, 6, 1));

        Assert.Null(template.VersionInForceOn(new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void VersionInForceOn_IgnoresDrafts()
    {
        var template = CreateTemplate();
        PublishedVersion(template, new DateOnly(2026, 1, 1));

        var draft = template.AddVersion(new DateOnly(2026, 2, 1));
        draft.AddLine(Guid.NewGuid(), 1m, UomId);

        // An unpublished protocol is not in force, whatever date it carries.
        Assert.Equal(1, template.VersionInForceOn(new DateOnly(2026, 3, 1))!.VersionNumber);
    }

    [Fact]
    public void RemoveLine_FromAPublishedVersion_Throws()
    {
        var template = CreateTemplate();
        var version = PublishedVersion(template, new DateOnly(2026, 1, 1));
        var lineId = version.Lines.First().Id;

        Assert.Throws<InvalidOperationException>(() => version.RemoveLine(lineId));
    }
}

public class LogicalKitTests
{
    private static readonly Guid UomId = Guid.NewGuid();

    [Fact]
    public void Create_UppercasesTheCode()
    {
        var kit = LogicalKit.Create("sut-01", "Suture Kit");

        Assert.Equal("SUT-01", kit.Code);
    }

    [Fact]
    public void Create_BlankCode_Throws()
    {
        Assert.Throws<ArgumentException>(() => LogicalKit.Create("  ", "Suture Kit"));
    }

    [Fact]
    public void AddComponent_SameItemTwice_Throws()
    {
        var kit = LogicalKit.Create("SUT-01", "Suture Kit");
        var itemId = Guid.NewGuid();
        kit.AddComponent(itemId, 2m, UomId);

        Assert.Throws<InvalidOperationException>(() => kit.AddComponent(itemId, 3m, UomId));
    }

    [Fact]
    public void AddComponent_NonPositiveQuantity_Throws()
    {
        var kit = LogicalKit.Create("SUT-01", "Suture Kit");

        Assert.Throws<ArgumentOutOfRangeException>(() => kit.AddComponent(Guid.NewGuid(), 0m, UomId));
    }

    [Fact]
    public void RemoveComponent_RemovesIt()
    {
        var kit = LogicalKit.Create("SUT-01", "Suture Kit");
        var component = kit.AddComponent(Guid.NewGuid(), 2m, UomId);

        kit.RemoveComponent(component.Id);

        Assert.Empty(kit.Components);
    }

    [Fact]
    public void RemoveComponent_ThatIsNotOnTheKit_Throws()
    {
        var kit = LogicalKit.Create("SUT-01", "Suture Kit");

        Assert.Throws<InvalidOperationException>(() => kit.RemoveComponent(Guid.NewGuid()));
    }
}
