using System.Reflection;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Regression guard for the ApproverId-spoofing gap fixed by <see cref="ApproverIdentityBehaviorTests"/>:
/// scans every command in the Application assembly for the exact shape that caused it (a permission-gated
/// command with a client-facing <c>Guid ApproverId</c> property) and fails if a future one is added without
/// also implementing <see cref="IRequireCallerAsApprover"/>. Differently-named identity fields (ReviewerId,
/// DecidedByEmployeeId, ...) are deliberately out of this automatic net -- some of those are legitimate
/// "assign this to someone else" fields (e.g. naming who will review an FPPE evaluation later), not a
/// "record who decided just now" field, so they need a human judgment call rather than a name-pattern match.
/// </summary>
public sealed class ApproverIdentityCoverageTests
{
    [Fact]
    public void EveryPermissionGatedCommandWithAnApproverIdProperty_ImplementsIRequireCallerAsApprover()
    {
        var assembly = typeof(IRequirePermission).Assembly;

        var offenders = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => typeof(IRequirePermission).IsAssignableFrom(t))
            .Where(t => t.GetProperty("ApproverId", typeof(Guid)) is not null)
            .Where(t => !typeof(IRequireCallerAsApprover).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(offenders.Count == 0,
            "These commands expose a client-facing Guid ApproverId but don't implement IRequireCallerAsApprover, " +
            "so ApproverIdentityBehavior never validates it against the caller's own identity: " +
            string.Join(", ", offenders));
    }

    // ---- Absence (HIS-180) --------------------------------------------------------------------------

    /// <summary>
    /// The commands that record no approver, by name, each with the reason it is still here.
    ///
    /// <para>
    /// <b>A list of names rather than an inferred set</b>, the way <c>CdsAlertFatigueRuleTests</c> names the
    /// alert kinds with no rule stream: an inferred exemption disappears silently when the code moves, and
    /// this list is meant to be a <b>work queue</b>. The test below also fails when a name on it stops being
    /// an offender, so an entry cannot outlive the problem it excuses.
    /// </para>
    /// </summary>
    private static readonly Dictionary<string, string> KnownWithoutAnApprover = new(StringComparer.Ordinal)
    {
        ["ApproveStockTransferCommand"] =
            "Carries Approved:bool and routes through StockTransfer's own workflow; who approved is not stored on the transfer at all.",
        ["ApproveDepartmentRequisitionCommand"] =
            "Same shape as the stock transfer, same gap: DepartmentRequisition has no approver column to write to.",
        ["ApproveCallBackEventCommand"] =
            "CallBackEvent has no approver field; the handler takes only IUnitOfWork, so nothing is available to record.",
    };

    [Fact]
    public void EveryApproveCommand_RecordsWhoApproved_EitherFromTheWireOrFromTheCaller()
    {
        // WHY THIS TEST EXISTS, and it is the point of the task rather than a note: the guard above selects
        // on .GetProperty("ApproverId", typeof(Guid)), so its population is commands that ALREADY carry the
        // thing it checks. A command with no approver was invisible to it by construction -- a search keyed
        // on the remedy cannot measure the problem.
        var assembly = typeof(IRequirePermission).Assembly;

        var handlersByRequest = assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .SelectMany(type => type.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>))
                .Select(i => (Request: i.GetGenericArguments()[0], Handler: type)))
            .GroupBy(pair => pair.Request)
            .ToDictionary(group => group.Key, group => group.Select(pair => pair.Handler).ToList());

        var approvals = assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(type => typeof(IRequirePermission).IsAssignableFrom(type))
            .Where(type => type.Name.StartsWith("Approve", StringComparison.Ordinal)
                           && type.Name.EndsWith("Command", StringComparison.Ordinal))
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .ToList();

        // A population of one would mean the selector broke, and the assertion would then pass vacuously.
        Assert.True(approvals.Count >= 15, $"Only {approvals.Count} Approve*Command types were found; the selector is wrong.");

        var withoutAnApprover = approvals
            .Where(type => !RecordsItsApprover(type, handlersByRequest))
            .Select(type => type.Name)
            .ToList();

        var unexcused = withoutAnApprover.Where(name => !KnownWithoutAnApprover.ContainsKey(name)).ToList();

        Assert.True(
            unexcused.Count == 0,
            "These approval commands record nobody as the approver: neither IRequireCallerAsApprover (a wire " +
            "field the behaviour checks against the caller) nor a handler taking ICurrentUserService (the " +
            "approver assigned from the authenticated principal). Fix it, or add it to " +
            $"{nameof(KnownWithoutAnApprover)} with a reason: {string.Join(", ", unexcused)}");

        // The other direction, so the list is a queue and not an amnesty.
        var fixedButStillListed = KnownWithoutAnApprover.Keys.Where(name => !withoutAnApprover.Contains(name)).ToList();

        Assert.True(
            fixedButStillListed.Count == 0,
            "These names are in the known-gap list but now record an approver -- remove them, so the list " +
            $"keeps meaning what it says: {string.Join(", ", fixedButStillListed)}");

        var vanished = KnownWithoutAnApprover.Keys.Where(name => approvals.All(type => type.Name != name)).ToList();

        Assert.True(
            vanished.Count == 0,
            $"These names are in the known-gap list but no such command exists any more: {string.Join(", ", vanished)}");
    }

    /// <summary>
    /// <b>Two shapes count, and that is deliberate.</b> A command implementing
    /// <see cref="IRequireCallerAsApprover"/> carries the approver on the wire and
    /// <c>ApproverIdentityBehavior</c> refuses it when it is not the caller's. A handler taking
    /// <see cref="ICurrentUserService"/> <b>assigns</b> the approver instead, which is the stronger shape —
    /// there is no field for a caller to disagree with (HIS-179).
    ///
    /// <para>
    /// A literal reading of "fails when the command carries no typed approver" would have made
    /// <c>ApproveDisciplinaryActionByHrCommand</c> — the command HIS-179 fixed by <em>removing</em> its
    /// approver field — the first offender this guard reported. A guard that pushes commands toward carrying
    /// a client-supplied identity would be arguing against the fix it is meant to protect.
    /// </para>
    ///
    /// <para>
    /// What this does <b>not</b> assert is that the handler <em>uses</em> what it takes. A constructor
    /// parameter is evidence of a dependency, not of a call, so the two commands fixed under HIS-180 also
    /// have behavioural tests reading the stored approver back for two different callers. This guard's job
    /// is to notice a <em>new</em> command with nowhere for the approver to come from.
    /// </para>
    /// </summary>
    private static bool RecordsItsApprover(Type command, Dictionary<Type, List<Type>> handlersByRequest) =>
        typeof(IRequireCallerAsApprover).IsAssignableFrom(command)
        || (handlersByRequest.TryGetValue(command, out var handlers)
            && handlers.Any(handler => handler.GetConstructors()
                .Any(constructor => constructor.GetParameters()
                    .Any(parameter => parameter.ParameterType == typeof(ICurrentUserService)))));
}
