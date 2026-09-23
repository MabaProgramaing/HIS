namespace GreenLand.Application.Common.Messaging;

/// <summary>
/// Declares that a permission-gated request exposing a client-facing <c>Guid? FacilityId</c> is readable
/// or writable across facilities, and says why (HIS-150).
///
/// <para>
/// <b>Why an attribute and not a fix.</b> <b>88</b> permission-gated request types declare a client-facing
/// <c>Guid? FacilityId</c> — not the 65 a grep of <c>*Query.cs</c> finds, because commands carry one too.
/// Deciding in one session which of them a group-level buyer or a corporate HR analyst may reach across
/// sites is dozens of product decisions, not an engineering task, and forcing them is how a scoping rule
/// gets set wrong in bulk. What this attribute does instead is turn an <b>invisible</b> population into a
/// <b>reviewed list</b>: nothing changes behaviour, but every request now states which of three things it
/// is, and the next one cannot be added without stating it too.
/// </para>
///
/// <para>
/// The three answers are <see cref="IFacilityScopedReportQuery"/> (restricted to the caller's facility),
/// <c>IInventoryFacilityScopedQuery</c> (the same, on inventory's own cross-facility permission), and this.
/// </para>
///
/// <para>
/// <b>A reason is required, not decorative.</b> "Cross-facility by design" and "nobody has got to it yet"
/// look identical in a type list; the reason is what distinguishes them, and what a later reviewer reads
/// when deciding whether the answer is still right.
/// </para>
///
/// <para>
/// <b>And <see cref="Pending"/> is what stops the second of those hiding inside the first.</b> Most members
/// of this population are genuinely cross-facility: a command's <c>FacilityId</c> is the facility the record
/// is being written <em>for</em> — scoping it would silently redirect the write rather than filter a read —
/// and a policy query's <c>FacilityId</c> selects <em>whose</em> policy to read. But a minority are ordinary
/// reads over people and analytics that almost certainly should be facility-scoped, and are not, and saying
/// "by design" about those would be untrue. Those set <c>Pending = true</c>, which
/// <c>FacilityScopeCoverageTests</c> counts and prints, so the backlog is a number in a test result rather
/// than a paragraph in a document nobody opens.
/// </para>
/// </summary>
/// <param name="reason">Why this crosses facilities. Written for a reviewer, not a compiler.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class CrossFacilityByDesignAttribute(string reason) : Attribute
{
    public string Reason { get; } = reason;

    /// <summary>
    /// <c>true</c> when this is <b>not</b> settled: the request reads across facilities today, nobody has
    /// decided that it should, and the decision is deferred rather than made. Distinct from a plain
    /// declaration so the undecided ones can be counted instead of blending into the deliberate ones.
    /// </summary>
    public bool Pending { get; init; }
}
