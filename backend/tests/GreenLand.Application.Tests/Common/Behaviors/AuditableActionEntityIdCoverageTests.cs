using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Which auditable actions can write an audit row nobody can join to a record (HIS-186).
///
/// <para>
/// <b>Why the row looks complete.</b> <c>IAuditableAction.EntityId</c> is a default interface member
/// returning null, and <c>AuditLoggingBehavior</c> falls back to reading a <c>Result&lt;Guid&gt;</c>
/// response. A request that overrides neither and returns neither writes a row carrying an action name and
/// an <c>EntityName</c> and <b>no id</b> — not wrong, <b>unjoinable</b>. It survives review because it looks
/// complete, and fails only when somebody asks "who changed this record" by the record's id.
/// </para>
///
/// <para>
/// <b>Why reflection and not a grep.</b> From outside the build the estimate was 201 files mentioning
/// <c>IAuditableAction</c> against 255 <c>EntityId =&gt;</c> overrides — <em>more overrides than files</em>,
/// because this codebase puts several commands in one feature file, so a per-file count cannot answer a
/// per-type question. Asked of the assembly: <b>400 auditable actions, of which 70 had neither</b>. Sixty-two
/// gained an override under HIS-186; <b>8 remain</b>, listed below.
/// </para>
///
/// <para>
/// <b>The eight are not oversights — they are commands with no single record to point at.</b> A bulk verify
/// names a list of orders; a sweep names none; an ABC analysis reclassifies every item in scope. For those, a
/// null id is the truthful answer, and inventing one (the first element of the list, say) would make the row
/// look joinable while pointing somewhere arbitrary. That is worse than empty.
/// </para>
/// </summary>
public sealed class AuditableActionEntityIdCoverageTests
{
    private static readonly Dictionary<string, string> KnownActionsWithNoEntityId = new(StringComparer.Ordinal)
    {
        ["BulkVerifyQueueOrdersCommand"] =
            "Takes IReadOnlyList<Guid> PharmacyOrderIds and verifies all of them. Naming one of them would make "
            + "the row look joinable to a single order it is not about; the orders' own verification rows carry "
            + "the per-order trail.",

        ["GenerateReplenishmentRecommendationsCommand"] =
            "Produces N recommendations across a location. There is no single record before the handler runs, "
            + "and the recommendations it creates each carry their own identity.",

        ["GenerateReplenishmentSuggestionsCommand"] =
            "Same shape one module over: a sweep across a warehouse that creates many suggestions, so the row "
            + "describes the sweep and not a record.",

        ["RebuildStockBalanceCommand"] =
            "A maintenance rebuild whose scope is optional filters (ItemId, WarehouseId, both nullable). With "
            + "neither supplied it rebuilds everything, so there is no id that describes what it did.",

        ["ReleaseQuarantinedStockCommand"] =
            "Carries ItemId and WarehouseId, and NEITHER is a record id -- they are the coordinates of a stock "
            + "balance. EntityName is QuarantineRelease, a thing the handler creates ledger entries for rather "
            + "than a row that exists up front.",

        ["RequestReservationExpirySweepCommand"] =
            "Takes no parameters at all: it is the permission-gated entry point for a scheduled sweep over every "
            + "stale reservation. An id here could only be invented.",

        ["ReserveProcedureMaterialsCommand"] =
            "Reserves every material a procedure template version requires, creating N reservations. Its two "
            + "ids are the template and the warehouse -- the inputs, not the record the row is about.",

        ["RunAbcAnalysisCommand"] =
            "Reclassifies every item in the period. Its parameters are two dates and two thresholds; there is no "
            + "record, which is why EntityName is the classification rather than an item.",
    };

    [Fact]
    public void EveryAuditableAction_CanBeJoinedToARecord_OrIsListedWithAReason()
    {
        var assembly = typeof(IAuditableAction).Assembly;

        var auditable = assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IAuditableAction).IsAssignableFrom(type))
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .ToList();

        Assert.True(auditable.Count >= 390, $"Only {auditable.Count} auditable actions were found; the selector is wrong.");

        var defaultEntityId = typeof(IAuditableAction).GetProperty(nameof(IAuditableAction.EntityId))!.GetMethod!;

        var unjoinable = auditable
            .Where(type => !CarriesAnId(type, defaultEntityId))
            .Select(type => type.Name)
            .ToList();

        var unexcused = unjoinable.Where(name => !KnownActionsWithNoEntityId.ContainsKey(name)).ToList();

        Assert.True(
            unexcused.Count == 0,
            "These auditable actions write a row with no entity id -- an action name, an EntityName, and "
            + "nothing to join to the record. Override EntityId, return Result<Guid>, or add it to "
            + $"{nameof(KnownActionsWithNoEntityId)} with a reason: {string.Join(", ", unexcused)}");

        var listedButFixed = KnownActionsWithNoEntityId.Keys.Where(name => !unjoinable.Contains(name)).ToList();

        Assert.True(
            listedButFixed.Count == 0,
            "These actions now carry an id but are still listed as not -- remove them: "
            + string.Join(", ", listedButFixed));

        var vanished = KnownActionsWithNoEntityId.Keys
            .Where(name => auditable.All(type => type.Name != name))
            .ToList();

        Assert.True(vanished.Count == 0, $"These listed actions no longer exist: {string.Join(", ", vanished)}");
    }

    /// <summary>
    /// The two ways a row gets an id, which are exactly the two <c>AuditLoggingBehavior</c> reads: the
    /// request overrides <c>EntityId</c>, or its response is a <c>Result&lt;Guid&gt;</c> the behaviour can
    /// unwrap. Nothing here asserts the id is the <em>right</em> one — that is a judgement per command, made
    /// when the override was written, and the reason this guard is about absence rather than correctness.
    /// </summary>
    private static bool CarriesAnId(Type type, System.Reflection.MethodInfo defaultEntityId)
    {
        var map = type.GetInterfaceMap(typeof(IAuditableAction));
        var index = Array.IndexOf(map.InterfaceMethods, defaultEntityId);

        var overridesEntityId = index >= 0 && map.TargetMethods[index].DeclaringType != typeof(IAuditableAction);

        if (overridesEntityId)
            return true;

        return type.GetInterfaces()
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))
            .Select(i => i.GetGenericArguments()[0])
            .Any(response => response == typeof(Result<Guid>));
    }

    [Fact]
    public void TheListIsEightAndEachEntryExplainsItself()
    {
        // The count is pinned deliberately. 70 before HIS-186, 8 after, and a change in either direction is
        // something a reader should have to look at: eight is small enough to enumerate and every entry says
        // why a null id is the truthful answer rather than a missing one.
        Assert.Equal(8, KnownActionsWithNoEntityId.Count);

        Assert.All(
            KnownActionsWithNoEntityId,
            entry => Assert.True(
                entry.Value.Length > 80,
                $"{entry.Key}'s reason is too short to be a reason a reviewer could disagree with."));
    }
}
