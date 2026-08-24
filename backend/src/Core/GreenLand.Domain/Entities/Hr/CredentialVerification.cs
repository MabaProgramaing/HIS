using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One Primary Source Verification attempt against a <see cref="Credential"/> (spec §23) -- an append-only history so a failed-then-retried verification is never lost.</summary>
public sealed class CredentialVerification : AuditableEntity
{
    public Guid CredentialId { get; private set; }

    public PsvStatus Status { get; private set; }

    public string RequestedBy { get; private set; } = null!;

    public DateTimeOffset RequestedAt { get; private set; }

    public string? VerificationMethod { get; private set; }

    public string? VerificationSource { get; private set; }

    public string? EvidenceNotes { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    private CredentialVerification()
    {
    }

    public static CredentialVerification Create(Guid credentialId, string requestedBy, DateTimeOffset requestedAt)
    {
        if (credentialId == Guid.Empty)
            throw new ArgumentException("Credential is required.", nameof(credentialId));

        if (string.IsNullOrWhiteSpace(requestedBy))
            throw new ArgumentException("Requested-by is required.", nameof(requestedBy));

        return new CredentialVerification
        {
            CredentialId = credentialId,
            Status = PsvStatus.Requested,
            RequestedBy = requestedBy.Trim(),
            RequestedAt = requestedAt
        };
    }

    public void StartVerification(string? method, string? source)
    {
        if (Status != PsvStatus.Requested)
            throw new InvalidOperationException("Only a requested verification can be started.");

        Status = PsvStatus.InProgress;
        VerificationMethod = string.IsNullOrWhiteSpace(method) ? null : method.Trim();
        VerificationSource = string.IsNullOrWhiteSpace(source) ? null : source.Trim();
    }

    public void Complete(PsvStatus result, string? evidenceNotes, DateTimeOffset completedAt)
    {
        if (Status is not (PsvStatus.Requested or PsvStatus.InProgress))
            throw new InvalidOperationException("Only a requested or in-progress verification can be completed.");

        if (result is not (PsvStatus.Verified or PsvStatus.Failed))
            throw new ArgumentException("A verification can only be completed as Verified or Failed.", nameof(result));

        Status = result;
        EvidenceNotes = string.IsNullOrWhiteSpace(evidenceNotes) ? null : evidenceNotes.Trim();
        CompletedAt = completedAt;
    }
}
