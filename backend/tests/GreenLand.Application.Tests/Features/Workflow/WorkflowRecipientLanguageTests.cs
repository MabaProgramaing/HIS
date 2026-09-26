using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.UiPreferences;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Workflow;

/// <summary>
/// Each recipient of a workflow notification is written to in their own language (HIS-230, spec §35).
///
/// <para>
/// <b>What HIS-207 could not reach.</b> It made the renderer locale-aware and read the locale from the
/// instance context — the only place available, because the context is serialised at
/// <c>StartWorkflowCommandHandler</c> long before recipients are resolved. One body was rendered before the
/// recipient loop and everyone got it, so <b>an Arabic-speaking approver received English whenever an
/// English-speaking colleague happened to start the workflow.</b> §35 says per-user, and a per-user
/// preference cannot reach a bag that was filled before the users were known.
/// </para>
///
/// <para>
/// <b>There is no template seeding of any kind in this system</b> — one production writer,
/// <c>CreateWorkflowTemplateCommandHandler</c>, and an empty table in a fresh database. So the <c>en</c>
/// fallback is a fallback <i>between rows that exist</i>, not a guarantee that one does, and these tests
/// author every template they rely on. A reader who assumes seed data will misread the fallback.
/// </para>
/// </summary>
public class WorkflowRecipientLanguageTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private const string TemplateCode = "TEST_PER_USER_LANGUAGE";
    private const string RoleName = "Approvers";

    private readonly AppUser _arabicReader;
    private readonly AppUser _englishReader;
    private readonly AppUser _noPreference;

    public WorkflowRecipientLanguageTests()
    {
        var role = Role.Create(RoleName, "Approvers for the language test");

        _arabicReader = User("amal", "Amal", "Approver");
        _englishReader = User("ed", "Ed", "Approver");
        _noPreference = User("pat", "Pat", "Approver");

        _arabicReader.SetPreferredLanguage("ar");
        _englishReader.SetPreferredLanguage("en");

        _fixture.DbContext.Roles.Add(role);
        _fixture.DbContext.AppUsers.AddRange(_arabicReader, _englishReader, _noPreference);
        _fixture.DbContext.SaveChanges();

        foreach (var user in new[] { _arabicReader, _englishReader, _noPreference })
        {
            user.AssignRole(role);
        }

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    // ---- (a) set and read back ---------------------------------------------------------------------

    [Fact]
    public async Task APreferredLanguageCanBeSetAndReadBack_AndBlankClearsIt()
    {
        var currentUser = new FakeCurrentUserService { UserId = _noPreference.Id };
        var set = new SetMyPreferredLanguageCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser);
        var get = new GetMyPreferredLanguageQueryHandler(_fixture.DbContext, currentUser);

        // Nothing chosen is the state every existing user is in, and it is not the same as English.
        var before = await get.Handle(new GetMyPreferredLanguageQuery(), CancellationToken.None);
        Assert.True(before.IsSuccess);
        Assert.Null(before.Value.PreferredLanguage);
        Assert.Equal(AppUser.SupportedLanguages, before.Value.Supported);

        var stored = await set.Handle(new SetMyPreferredLanguageCommand("AR"), CancellationToken.None);
        Assert.True(stored.IsSuccess, stored.IsFailure ? stored.FirstError.Message : null);

        // Normalised on the way in, because it has to match a template locale stored trimmed and lower-cased.
        Assert.Equal("ar", stored.Value.PreferredLanguage);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal("ar", (await get.Handle(new GetMyPreferredLanguageQuery(), CancellationToken.None)).Value.PreferredLanguage);

        // Back to no preference through the same call: a person can undo the choice they made.
        var cleared = await set.Handle(new SetMyPreferredLanguageCommand("  "), CancellationToken.None);
        Assert.True(cleared.IsSuccess);
        Assert.Null(cleared.Value.PreferredLanguage);
    }

    [Fact]
    public void AnUnsupportedLanguageIsRefused_ByTheValidatorAndByTheEntity()
    {
        // Both layers, because the entity is the one that cannot be bypassed and the validator is the one
        // that produces a 400 rather than a 500.
        var validator = new SetMyPreferredLanguageCommandValidator();

        Assert.False(validator.Validate(new SetMyPreferredLanguageCommand("Arabic")).IsValid);
        Assert.False(validator.Validate(new SetMyPreferredLanguageCommand("fr")).IsValid);
        Assert.True(validator.Validate(new SetMyPreferredLanguageCommand(null)).IsValid);
        Assert.True(validator.Validate(new SetMyPreferredLanguageCommand("ar")).IsValid);

        Assert.Throws<ArgumentException>(() => User("x", "X", "Y").SetPreferredLanguage("Arabic"));
    }

    // ---- (b) and (d): the point of the task --------------------------------------------------------

    [Fact]
    public async Task TwoRecipientsWithDifferentLanguages_EachReceiveTheirOwn()
    {
        // THE assertion that distinguishes rendering per recipient from rendering once for the instance.
        // Before this change both of these came out in whatever language the instance named.
        PublishTemplate("en", "Approval required", "Please review {{requestName}}.");
        PublishTemplate("ar", "مطلوب اعتماد", "يرجى مراجعة {{requestName}}.");

        await RunAsync("""{"locale":"en","requestName":"Leave"}""");

        Assert.Equal("مطلوب اعتماد", TitleFor(_arabicReader));
        Assert.Equal("Approval required", TitleFor(_englishReader));
    }

    [Fact]
    public async Task ARecipientWhoPrefersArabic_GetsArabicEvenWhenTheInstanceSaysEnglish()
    {
        // The initiator's language is the instance's; the recipient's is their own. Option (B) of the
        // original design -- carry the initiator's locale -- would have failed exactly here.
        PublishTemplate("en", "Approval required", "Please review {{requestName}}.");
        PublishTemplate("ar", "مطلوب اعتماد", "يرجى مراجعة {{requestName}}.");

        await RunAsync("""{"locale":"en","requestName":"طلب إجازة"}""");

        Assert.Contains("يرجى مراجعة", BodyFor(_arabicReader));
    }

    // ---- (c) the fallback, which must not regress --------------------------------------------------

    [Fact]
    public async Task ARecipientWithNoPreference_TakesTheInstanceLocaleExactlyAsBefore()
    {
        PublishTemplate("en", "Approval required", "Please review {{requestName}}.");
        PublishTemplate("ar", "مطلوب اعتماد", "يرجى مراجعة {{requestName}}.");

        await RunAsync("""{"locale":"ar","requestName":"طلب"}""");

        // Unchanged behaviour: no preference means "whatever the sender would have sent anyway".
        Assert.Equal("مطلوب اعتماد", TitleFor(_noPreference));
    }

    [Fact]
    public async Task ARecipientWhoseLanguageHasNoTemplate_StillGetsTheEnglishOne()
    {
        // Only English is published. The Arabic reader must not be silenced -- HIS-207's en fallback
        // carries them, and this task must not have broken it by moving where the locale comes from.
        PublishTemplate("en", "Approval required", "Please review {{requestName}}.");

        await RunAsync("""{"requestName":"Leave"}""");

        Assert.Equal("Approval required", TitleFor(_arabicReader));
        Assert.Equal("Approval required", TitleFor(_englishReader));
        Assert.Equal("Approval required", TitleFor(_noPreference));
    }

    // ---- (e) the number this change could have ruined ----------------------------------------------

    [Fact]
    public async Task RenderingIsOncePerLocale_NotOncePerRecipient()
    {
        // The risk in moving a render inside a loop is an N+1 on the template tables. Three recipients
        // read two languages here, so the template lookups must be bounded by the LANGUAGES, not the people.
        PublishTemplate("en", "Approval required", "Please review {{requestName}}.");
        PublishTemplate("ar", "مطلوب اعتماد", "يرجى مراجعة {{requestName}}.");

        using var scope = _fixture.QueryCounter.Measure("one notification step, three recipients, two locales");

        await RunAsync("""{"locale":"en","requestName":"Leave"}""");

        var templateQueries = scope.Commands
            .Count(sql => sql.Contains("WorkflowNotificationTemplates", StringComparison.Ordinal));

        // Two: one per distinct locale. A per-recipient render would make it three, and would make it
        // forty for a step that notifies forty people.
        Assert.Equal(2, templateQueries);
    }

    [Fact]
    public async Task AllRecipientsSharingOneLocale_CostWhatASingleRenderCost()
    {
        // The regression guard for the common case: everybody on one language must be no more expensive
        // than it was before this task, which rendered exactly once.
        PublishTemplate("en", "Approval required", "Please review {{requestName}}.");

        foreach (var user in await _fixture.DbContext.AppUsers.ToListAsync())
        {
            user.SetPreferredLanguage("en");
        }

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        using var scope = _fixture.QueryCounter.Measure("one notification step, three recipients, one locale");

        await RunAsync("""{"locale":"en","requestName":"Leave"}""");

        Assert.Equal(
            1,
            scope.Commands.Count(sql => sql.Contains("WorkflowNotificationTemplates", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AStepWithNoTemplateCode_StillRendersItsInlineTextOnce()
    {
        // The other branch, kept whole: there is nothing localised to choose between, so the inline title
        // and body are rendered once for everybody and no template is queried at all.
        using var scope = _fixture.QueryCounter.Measure("inline notification step");

        await RunAsync("""{"requestName":"Leave"}""", inlineText: true);

        Assert.Equal(
            0,
            scope.Commands.Count(sql => sql.Contains("WorkflowNotificationTemplates", StringComparison.Ordinal)));

        Assert.Equal("Review Leave", TitleFor(_arabicReader));
        Assert.Equal("Review Leave", TitleFor(_englishReader));
    }

    // ---- fixture -----------------------------------------------------------------------------------

    private static AppUser User(string username, string first, string last) =>
        AppUser.Create(username, "hash", PersonName.Create(first, last), ContactInfo.Create($"{username}@example.test"));

    private void PublishTemplate(string locale, string subject, string body)
    {
        var template = WorkflowNotificationTemplate.Create(
            TemplateCode, WorkflowNotificationChannel.InApp, locale, $"{locale} template");

        _fixture.DbContext.WorkflowNotificationTemplates.Add(template);
        _fixture.DbContext.SaveChanges();

        var version = WorkflowNotificationTemplateVersion.Create(template.Id, 1, subject, body, "requestName");
        version.Publish(_noPreference.Id, _clock.UtcNow);

        _fixture.DbContext.WorkflowNotificationTemplateVersions.Add(version);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>One notification step addressed to the whole role, then a terminal step.</summary>
    private static WorkflowGraph Graph(bool inlineText)
    {
        var rendering = inlineText
            ? "\"notificationTitle\": \"Review {{requestName}}\", \"notificationBody\": \"Please review {{requestName}}.\""
            : "\"templateCode\": \"" + TemplateCode + "\"";

        var json = $$"""
        {
          "start": "notify",
          "steps": [
            {
              "key": "notify",
              "type": "Notification",
              {{rendering}},
              "recipient": { "resolver": "Role", "roleName": "{{RoleName}}" },
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

        Assert.True(WorkflowGraphParser.TryParse(json, out var graph, out var errors), string.Join("; ", errors));

        return graph!;
    }

    private async Task RunAsync(string contextJson, bool inlineText = false)
    {
        var definition = WorkflowDefinition.Create("TEST_USER_LOCALE", "Per-user locale test", "workflow", "Test", null);
        _fixture.DbContext.PlatformWorkflowDefinitions.Add(definition);
        await _fixture.DbContext.SaveChangesAsync();

        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, "{}", null);
        _fixture.DbContext.WorkflowDefinitionVersions.Add(version);
        await _fixture.DbContext.SaveChangesAsync();

        var instance = WorkflowInstance.Create(
            definition.Id, version.Id, "TEST_USER_LOCALE", "workflow", "Test", Guid.NewGuid().ToString(),
            "BK-1", contextJson, _noPreference.Id, _clock.UtcNow);

        _fixture.DbContext.PlatformWorkflowInstances.Add(instance);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var engine = new WorkflowEngine(_fixture.DbContext, _clock);
        var result = await engine.RunAsync(instance, Graph(inlineText), "notify", CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>
    /// The step notification addressed to one user. Filtered by category rather than taken as the only
    /// row: the graph also reaches a Terminal step, where the engine notifies the initiator separately.
    /// </summary>
    private WorkflowNotification NotificationFor(AppUser user) =>
        _fixture.DbContext.WorkflowNotifications.AsNoTracking()
            .Single(n => n.RecipientId == user.Id && n.Category == WorkflowNotificationCategories.WorkflowStep);

    private string TitleFor(AppUser user) => NotificationFor(user).Title;

    private string BodyFor(AppUser user) => NotificationFor(user).Body;

    public void Dispose() => _fixture.Dispose();
}
