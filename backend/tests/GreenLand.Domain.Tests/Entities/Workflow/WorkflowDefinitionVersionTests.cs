using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Domain.Tests.Entities.Workflow;

public class WorkflowDefinitionVersionTests
{
    private static WorkflowDefinitionVersion CreateDraft() =>
        WorkflowDefinitionVersion.Create(Guid.NewGuid(), 1, "{}", "Initial draft.");

    [Fact]
    public void Publish_FromDraft_SetsPublishedStateAndMetadata()
    {
        var version = CreateDraft();
        var publisher = Guid.NewGuid();
        var publishedAt = DateTimeOffset.UtcNow;

        version.Publish(publisher, publishedAt);

        Assert.Equal(WorkflowDefinitionVersionStatus.Published, version.Status);
        Assert.Equal(publisher, version.PublishedBy);
        Assert.Equal(publishedAt, version.PublishedAt);
    }

    [Fact]
    public void UpdateSteps_OnPublishedVersion_Throws()
    {
        var version = CreateDraft();
        version.Publish(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => version.UpdateSteps("{\"changed\":true}", null));
    }

    [Fact]
    public void Publish_Twice_Throws()
    {
        var version = CreateDraft();
        version.Publish(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => version.Publish(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Deprecate_OnDraft_Throws()
    {
        var version = CreateDraft();

        Assert.Throws<InvalidOperationException>(version.Deprecate);
    }

    [Fact]
    public void UpdateSteps_OnInvalidVersion_ReturnsItToDraft()
    {
        var version = CreateDraft();
        version.MarkInvalid();

        version.UpdateSteps("{\"fixed\":true}", "Fixed validation errors.");

        Assert.Equal(WorkflowDefinitionVersionStatus.Draft, version.Status);
    }
}
