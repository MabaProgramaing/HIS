using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Workflow;

/// <summary>
/// A workflow notification renders in the locale the instance asks for (HIS-207).
///
/// <para>
/// <b>What was wrong.</b> <c>WorkflowEngine.RenderFromTemplateAsync</c> filtered
/// <c>t.Locale == "en"</c>, hard-coded. The authoring surface takes a locale
/// (<c>CreateWorkflowTemplateCommand(… string Locale …)</c>) and stores it — so an administrator could
/// author and publish an Arabic template through the supported command surface and <b>nothing would ever
/// render it</b>. It failed loudly rather than silently, naming the locale in the error, which is the one
/// redeeming detail: an administrator who read it could diagnose the cause.
/// </para>
///
/// <para>
/// <b>Which side moved, and why that one.</b> The platform requirements settle it. <b>NTF-TPL-001</b>:
/// <i>"Templates MUST have stable code, version, channel, locale, subject/title, body and allowed variable
/// schema."</i> §32 lists <i>"Localization and language selection"</i> as a notification-platform
/// responsibility, and the requirements' own worked example says an Arabic template <i>"is maintained as a
/// separate localized template version."</i> Refusing non-English at authoring time would have contradicted
/// all three.
/// </para>
/// </summary>
public class WorkflowTemplateLocaleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private const string TemplateCode = "TEST_APPROVAL_REQUIRED";

    private AppUser _recipient = null!;

    public WorkflowTemplateLocaleTests()
    {
        _recipient = AppUser.Create(
            "nurse.a", "hash", PersonName.Create("Nadia", "Nurse"), ContactInfo.Create("nadia@example.test"));

        _fixture.DbContext.AppUsers.Add(_recipient);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void PublishTemplate(string locale, string subject, string body)
    {
        var template = WorkflowNotificationTemplate.Create(
            TemplateCode, WorkflowNotificationChannel.InApp, locale, $"{locale} template");

        _fixture.DbContext.WorkflowNotificationTemplates.Add(template);
        _fixture.DbContext.SaveChanges();

        var version = WorkflowNotificationTemplateVersion.Create(template.Id, 1, subject, body, "requestName");
        version.Publish(_recipient.Id, _clock.UtcNow);

        _fixture.DbContext.WorkflowNotificationTemplateVersions.Add(version);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>One notification step naming the template, then a terminal step.</summary>
    private static WorkflowGraph Graph(Guid recipientId)
    {
        var json = $$"""
        {
          "start": "notify",
          "steps": [
            {
              "key": "notify",
              "type": "Notification",
              "templateCode": "{{TemplateCode}}",
              "recipient": { "resolver": "SpecificUser", "userId": "{{recipientId}}" },
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

        Assert.True(WorkflowGraphParser.TryParse(json, out var graph, out var errors), string.Join("; ", errors));

        return graph!;
    }

    private async Task<WorkflowInstance> RunAsync(string contextJson)
    {
        var definition = WorkflowDefinition.Create(
            "TEST_LOCALE", "Locale test", "workflow", "Test", null);
        _fixture.DbContext.PlatformWorkflowDefinitions.Add(definition);
        await _fixture.DbContext.SaveChangesAsync();

        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, "{}", null);
        _fixture.DbContext.WorkflowDefinitionVersions.Add(version);
        await _fixture.DbContext.SaveChangesAsync();

        var instance = WorkflowInstance.Create(
            definition.Id, version.Id, "TEST_LOCALE", "workflow", "Test", Guid.NewGuid().ToString(),
            "BK-1", contextJson, _recipient.Id, _clock.UtcNow);

        _fixture.DbContext.PlatformWorkflowInstances.Add(instance);
        await _fixture.DbContext.SaveChangesAsync();

        var engine = new WorkflowEngine(_fixture.DbContext, _clock);
        var result = await engine.RunAsync(instance, Graph(_recipient.Id), "notify", CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return instance;
    }

    /// <summary>
    /// The notification the template step produced. Filtered by category rather than taken as the only row:
    /// the graph also reaches a Terminal step, and the engine notifies the initiator of the outcome there.
    /// </summary>
    private WorkflowNotification Notification() =>
        _fixture.DbContext.WorkflowNotifications.AsNoTracking()
            .Single(n => n.Category == WorkflowNotificationCategories.WorkflowStep);

    // ---- The case that was impossible --------------------------------------------------------------

    [Fact]
    public async Task AnArabicTemplateRendersForAnInstanceThatAsksForArabic()
    {
        // This is the assertion the defect would have failed: before HIS-207 the renderer filtered
        // Locale == "en" and this instance would have rendered the English template instead.
        PublishTemplate("en", "Approval required", "Please review {{requestName}}.");
        PublishTemplate("ar", "مطلوب اعتماد", "يرجى مراجعة {{requestName}}.");

        await RunAsync("""{"locale":"ar","requestName":"طلب إجازة"}""");

        var notification = Notification();

        Assert.Equal("مطلوب اعتماد", notification.Title);
        Assert.Contains("يرجى مراجعة", notification.Body);
        Assert.Contains("طلب إجازة", notification.Body);
    }

    [Fact]
    public async Task AnInstanceThatNamesNoLocale_StillRendersEnglish()
    {
        // The half that is easy to break: every instance in the system today carries no locale key, and
        // all of them must keep working exactly as before.
        PublishTemplate("en", "Approval required", "Please review {{requestName}}.");

        await RunAsync("""{"requestName":"Leave request"}""");

        Assert.Equal("Approval required", Notification().Title);
        Assert.Contains("Leave request", Notification().Body);
    }

    [Fact]
    public async Task AnInstanceAskingForALocaleWithNoTemplate_FallsBackToEnglish()
    {
        // Falling back rather than failing: adding a locale to a context must never silently stop
        // notifications that worked before.
        PublishTemplate("en", "Approval required", "Please review {{requestName}}.");

        await RunAsync("""{"locale":"fr","requestName":"Leave request"}""");

        Assert.Equal("Approval required", Notification().Title);
    }

    [Theory]
    [InlineData("AR")]
    [InlineData("  ar  ")]
    public async Task ALocaleIsMatchedTheWayTheTemplateStoredIt(string locale)
    {
        // WorkflowNotificationTemplate.Create trims and lower-cases the locale it stores, so the lookup
        // has to do the same or an administrator's template becomes unreachable by a capitalisation.
        PublishTemplate("en", "Approval required", "Please review {{requestName}}.");
        PublishTemplate("ar", "مطلوب اعتماد", "يرجى مراجعة {{requestName}}.");

        await RunAsync($$"""{"locale":"{{locale}}","requestName":"طلب"}""");

        Assert.Equal("مطلوب اعتماد", Notification().Title);
    }

    [Fact]
    public async Task WithNoPublishedTemplateAtAll_TheFailureNamesBothLocalesTried()
    {
        // An error naming only the fallback would send a reader looking for the wrong template.
        var definition = WorkflowDefinition.Create("TEST_LOCALE", "Locale test", "workflow", "Test", null);
        _fixture.DbContext.PlatformWorkflowDefinitions.Add(definition);
        await _fixture.DbContext.SaveChangesAsync();

        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, "{}", null);
        _fixture.DbContext.WorkflowDefinitionVersions.Add(version);
        await _fixture.DbContext.SaveChangesAsync();

        var instance = WorkflowInstance.Create(
            definition.Id, version.Id, "TEST_LOCALE", "workflow", "Test", Guid.NewGuid().ToString(),
            "BK-1", """{"locale":"ar"}""", _recipient.Id, _clock.UtcNow);

        _fixture.DbContext.PlatformWorkflowInstances.Add(instance);
        await _fixture.DbContext.SaveChangesAsync();

        var engine = new WorkflowEngine(_fixture.DbContext, _clock);
        var result = await engine.RunAsync(instance, Graph(_recipient.Id), "notify", CancellationToken.None);

        Assert.True(result.IsFailure);

        // The engine wraps a failing step as Workflow.RuntimeFailure and carries the step's own message
        // through as the reason, so the detail -- not the code -- is where the diagnosis lives.
        Assert.Equal("Workflow.RuntimeFailure", result.FirstError.Code);
        Assert.Contains("No published in-app template exists", result.FirstError.Message, StringComparison.Ordinal);
        Assert.Contains("locale ar", result.FirstError.Message, StringComparison.Ordinal);
        Assert.Contains("none for en either", result.FirstError.Message, StringComparison.Ordinal);
    }

    public void Dispose() => _fixture.Dispose();
}
