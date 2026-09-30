using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

/// <summary>
/// Two-person control on a destruction, at the entity that owns both identities (HIS-190).
///
/// <para>
/// <b>Why the rule lives here and not only in the handler.</b> Three call sites approve a disposal — the
/// command handler, the workflow outcome handler, and <c>InventoryStockGateway</c>'s pharmacy path — and a
/// rule with no single home is a rule the second door does not have (HIS-177). <c>DisposalRequest</c> owns
/// <c>RequestedByUserId</c> and <c>ApprovedByUserId</c>, so "the approver is not the requester" is an
/// invariant over its own state and needs nothing injected to decide it.
/// </para>
///
/// <para>
/// The handler still asks <see cref="DisposalRequest.IsRequestedBy"/> first, so the caller gets a named
/// refusal rather than a generic conflict — but it asks the <em>same predicate</em> rather than
/// re-implementing the comparison, so the two cannot disagree about who the requester was.
/// </para>
/// </summary>
public class DisposalRequestTests
{
    private static readonly Guid Requester = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Approver = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static DisposalRequest Submitted(Guid? requestedByUserId)
    {
        var request = DisposalRequest.Create(
            _ => "DSP-1",
            Guid.NewGuid(),
            5m,
            Guid.NewGuid(),
            Guid.NewGuid(),
            DisposalReason.Expired,
            DisposalMethod.PharmaceuticalWaste,
            "Past expiry.",
            DateTimeOffset.UtcNow,
            requestedByUserId: requestedByUserId);

        request.Submit();

        return request;
    }

    [Fact]
    public void TheRequesterCannotApproveTheirOwnDisposal()
    {
        var request = Submitted(Requester);

        var exception = Assert.Throws<InvalidOperationException>(
            () => request.Approve(Requester, DateTimeOffset.UtcNow));

        // The message says what the rule is for, not just that it was broken: destruction is irreversible,
        // so the second person is the control rather than a formality.
        Assert.Contains("second person", exception.Message, StringComparison.Ordinal);

        // And the refusal leaves the request where it was.
        Assert.Equal(DisposalRequestStatus.Submitted, request.Status);
        Assert.Null(request.ApprovedByUserId);
    }

    [Fact]
    public void AnyoneElseApproves()
    {
        // The half that makes the other half mean something: a rule that refused everybody would also
        // have satisfied the test above.
        var request = Submitted(Requester);

        request.Approve(Approver, DateTimeOffset.UtcNow);

        Assert.Equal(DisposalRequestStatus.Approved, request.Status);
        Assert.Equal(Approver, request.ApprovedByUserId);
    }

    [Fact]
    public void ADisposalWithNoRecordedRequester_IsNotRefused()
    {
        // A missing requester is not evidence that this approver was the requester. Rows raised before the
        // field existed have none, and neither does the pharmacy gateway path, which creates and approves
        // in one call because the authorisation happened on its own side. Ported from JournalEntry's
        // maker-checker, which needed the same "is not null" half for its historical rows.
        var request = Submitted(requestedByUserId: null);

        request.Approve(Approver, DateTimeOffset.UtcNow);

        Assert.Equal(DisposalRequestStatus.Approved, request.Status);
    }

    [Fact]
    public void AnApprovalWithNoApprover_IsNotRefusedEither()
    {
        // The workflow outcome handler passes null: the platform decided, and no single user is the
        // approver. IsRequestedBy is false for null, so that path is unaffected by this rule.
        var request = Submitted(Requester);

        request.Approve(approvedByUserId: null, DateTimeOffset.UtcNow);

        Assert.Equal(DisposalRequestStatus.Approved, request.Status);
        Assert.Null(request.ApprovedByUserId);
    }
}
