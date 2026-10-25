using System.Text.RegularExpressions;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Messaging;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// A command sent from an integration-event handler must be system-dispatched (HIS-206).
///
/// <para>
/// <b>Why this is a property and not a fact.</b> <c>InProcessIntegrationEventPublisher</c> re-raises inside
/// the caller's transaction and request scope, so an <c>INotificationHandler&lt;IntegrationEventNotification&gt;</c>
/// that sends a permission-gated command is checked against <i>whoever happened to trigger the event</i> —
/// a storekeeper posting stock, say, being asked for a billing permission. HIS-182's worker found exactly
/// one such handler and said so: <i>"that is a fact about today, not a property of the design."</i>
/// </para>
///
/// <para>
/// <b>And the designed replacement makes it stricter, not looser.</b> The publisher's own summary says the
/// in-process leg is temporary and that <c>OutboxDispatcher</c> becomes the delivery path. Under an async
/// dispatcher there is <b>no user scope at all</b>, so <c>ISystemDispatchedRequest</c> is the right
/// requirement under both transports.
/// </para>
///
/// <para>
/// <b>WHAT THIS GUARD ACTUALLY WALKS, stated plainly because it is not a call graph.</b> It finds every
/// handler of <see cref="IntegrationEventNotification"/> by reflection, locates each one's source file, and
/// reads the command type names that file constructs. That is a <i>source-text</i> walk, and its limits are
/// real:
/// </para>
///
/// <list type="bullet">
/// <item><b>It is file-granular, not class-granular.</b> A command named anywhere in a handler's file is
/// attributed to that handler. This over-approximates, which is the safe direction: it can demand that more
/// commands be marked, never fewer.</item>
/// <item><b>It does not follow calls.</b> A handler that calls a helper which sends a command is invisible
/// to it. <see cref="ADispatchingHandlerThatNamesNoCommand_IsRefused"/> exists to turn that blind spot into
/// a failing test rather than silence: a handler that injects a sender but names no command must be doing
/// it indirectly.</item>
/// <item><b>It cannot see a command chosen at run time</b> — from a variable, a factory or a switch
/// returning <c>IRequest</c>. Nothing in this codebase does that today; if one appears, it passes unseen.</item>
/// </list>
///
/// <para>
/// A narrower guard that names its own blind spot is worth more than none, and far more than one claiming
/// coverage it does not have. The alternative — real IL analysis — is a different kind of thing from a unit
/// test and was not worth it for a population this size.
/// </para>
/// </summary>
public sealed class IntegrationEventCommandDispatchCoverageTests
{
    /// <summary>
    /// Commands an integration-event handler sends that are deliberately <b>not</b> system-dispatched, each
    /// with the reason.
    ///
    /// <para>
    /// A list of names rather than an inferred set, the shape <c>ApproverIdentityCoverageTests</c>
    /// established: an inferred exemption disappears silently when the code moves, and this list is meant
    /// to be a work queue. <see cref="TheAllowListHoldsNoCommandThatIsAlreadyCompliant"/> fails when an
    /// entry stops being an offender, so an entry cannot outlive the problem it excuses.
    /// </para>
    ///
    /// <para>
    /// <b>It holds one entry.</b> The walk first found one command (<c>CreateSystemJournalEntryCommand</c>),
    /// already marked. The pharmacy charge bridge then added <c>IssueCustomerCreditNoteCommand</c>, which its
    /// file constructs but hands straight to the command's handler rather than to the pipeline.
    /// </para>
    /// </summary>
    private static readonly Dictionary<string, string> KnownNotSystemDispatched = new(StringComparer.Ordinal)
    {
        // PharmacyChargeCaptureHandler credits returned medication by calling IssueCustomerCreditNoteCommandHandler
        // directly (PatientChargeCredits), never through ISender, so AuthorizationBehavior does not run and the
        // triggering user's grants are not consulted. The same command stays permission-gated when a user sends it.
        ["IssueCustomerCreditNoteCommand"] = "Handled in-process by PatientChargeCredits, not dispatched through the pipeline.",
    };

    [Fact]
    public void EveryCommandSentFromAnIntegrationEventHandler_IsSystemDispatched()
    {
        var offenders = new List<string>();

        foreach (var (handler, commands) in CommandsByHandler())
        {
            foreach (var command in commands)
            {
                if (typeof(ISystemDispatchedRequest).IsAssignableFrom(command))
                    continue;

                if (KnownNotSystemDispatched.ContainsKey(command.Name))
                    continue;

                offenders.Add($"{command.Name} (sent from {handler.Name})");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "These commands are dispatched from an integration-event handler but do not implement "
            + "ISystemDispatchedRequest, so AuthorizationBehavior checks them against whoever happened to "
            + "trigger the event -- and under the designed async transport there will be no caller at all. "
            + "Mark them ISystemDispatchedRequest, or add them to KnownNotSystemDispatched with the reason: "
            + string.Join(", ", offenders.OrderBy(o => o, StringComparer.Ordinal)));
    }

    [Fact]
    public void TheAllowListHoldsNoCommandThatIsAlreadyCompliant()
    {
        // An entry cannot outlive the problem it excuses.
        var stale = KnownNotSystemDispatched.Keys
            .Where(name => CommandsByHandler()
                .SelectMany(pair => pair.Commands)
                .Any(command => command.Name == name && typeof(ISystemDispatchedRequest).IsAssignableFrom(command)))
            .ToList();

        Assert.True(
            stale.Count == 0,
            "These are on the allow-list but now implement ISystemDispatchedRequest. Remove them: "
            + string.Join(", ", stale));
    }

    [Fact]
    public void ADispatchingHandlerThatNamesNoCommand_IsRefused()
    {
        // The blind spot, made loud. A handler that injects ISender/IMediator is sending something; if the
        // source-text walk finds no command in its file, the send is indirect and this guard cannot see it.
        // Failing here is the honest outcome -- it says "somebody has to look" rather than reporting
        // coverage that is not there.
        var blind = Handlers()
            .Where(InjectsASender)
            .Where(handler => CommandNamesIn(SourceOf(handler) ?? string.Empty).Count == 0)
            .Select(handler => handler.Name)
            .ToList();

        Assert.True(
            blind.Count == 0,
            "These integration-event handlers take a sender but their source names no command, so they "
            + "dispatch indirectly and this guard cannot follow them. Check them by hand and either inline "
            + "the command construction or widen this guard: " + string.Join(", ", blind));
    }

    [Fact]
    public void TheWalkFoundSomethingToCheck()
    {
        // Asserted rather than assumed: if the reflection or the file search stopped matching, every test
        // above would pass vacuously and go on passing.
        var handlers = Handlers();

        Assert.NotEmpty(handlers);
        Assert.All(handlers, handler => Assert.NotNull(SourceOf(handler)));

        // At least one handler really does dispatch, so the walk has a live subject rather than only
        // proving that nobody sends anything.
        Assert.NotEmpty(CommandsByHandler().SelectMany(pair => pair.Commands));
    }

    // ---- The walk ----------------------------------------------------------------------------------

    private static List<Type> Handlers() =>
        typeof(IRequirePermission).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => typeof(INotificationHandler<IntegrationEventNotification>).IsAssignableFrom(t))
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToList();

    private static List<(Type Handler, List<Type> Commands)> CommandsByHandler()
    {
        var assembly = typeof(IRequirePermission).Assembly;

        return Handlers()
            .Select(handler =>
            {
                var named = CommandNamesIn(SourceOf(handler) ?? string.Empty);

                var commands = named
                    .Select(name => assembly.GetTypes().FirstOrDefault(t => t.Name == name && IsARequest(t)))
                    .Where(t => t is not null)
                    .Select(t => t!)
                    .ToList();

                return (handler, commands);
            })
            .ToList();
    }

    private static bool IsARequest(Type type) =>
        type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>));

    private static bool InjectsASender(Type handler) =>
        handler.GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Any(p => p.ParameterType == typeof(ISender)
                      || p.ParameterType == typeof(IMediator)
                      || p.ParameterType == typeof(IPublisher));

    /// <summary>Every <c>new SomethingCommand(</c> the text constructs.</summary>
    private static HashSet<string> CommandNamesIn(string source) =>
        Regex.Matches(source, @"new\s+(\w+Command)\s*[\(\{]")
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// The file a handler is declared in. Searched rather than mapped, because several of these handlers
    /// live inside a larger feature file whose name does not match the type.
    /// </summary>
    private static string? SourceOf(Type handler)
    {
        var declaration = new Regex($@"\bclass\s+{Regex.Escape(handler.Name)}\b");

        foreach (var file in Directory.EnumerateFiles(
                     Path.Combine(RepositoryRoot(), "backend", "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            var text = File.ReadAllText(file);

            if (declaration.IsMatch(text))
                return text;
        }

        return null;
    }

    /// <summary>Walks up from the test assembly, the way <c>PharmacyPlanCoverageTests</c> does.</summary>
    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CHANGELOG.md")))
                return directory.FullName;
        }

        throw new InvalidOperationException("CHANGELOG.md not found above " + AppContext.BaseDirectory);
    }
}
