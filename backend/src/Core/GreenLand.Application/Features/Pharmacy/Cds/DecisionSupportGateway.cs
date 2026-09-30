using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Pharmacy.Cds;

/// <summary>One finding as the knowledge source reported it, before pharmacy decides how loudly to show it.</summary>
public sealed record DecisionSupportFinding(
    Guid ClinicalAlertId,
    CdsRuleKind Kind,
    VerificationIssueType IssueType,
    VerificationIssueSeverity SourceSeverity,
    string Message,
    string? Recommendation,
    string Source,
    string? RuleVersion,
    bool AlreadyOverridden);

/// <summary>
/// What the knowledge source said, and whether it said anything at all (spec §17; HIS-087).
///
/// <see cref="Status"/> is the point of the type. A call that failed and a call that found nothing
/// are the same empty list and utterly different facts, and a screen that cannot tell them apart
/// will show a clean bill of health for an order nobody checked.
/// </summary>
public sealed record DecisionSupportResult(
    CdsKnowledgeSourceStatus Status,
    string? KnowledgeSourceVersion,
    IReadOnlyList<DecisionSupportFinding> Findings,
    string? FailureReason = null)
{
    public bool IsDegraded => Status is not CdsKnowledgeSourceStatus.Available;

    public static DecisionSupportResult Degraded(CdsKnowledgeSourceStatus status, string reason) =>
        new(status, null, [], reason);
}

/// <summary>
/// The seam pharmacy asks the EMR's decision support through (spec §17, §19).
///
/// It exists so that "the source did not answer" is a value this code can carry, rather than an
/// exception somebody swallows on the way past. Today the knowledge base is in the same database,
/// so the call cannot time out over a wire — but it can fail, and when pharmacy and the EMR are
/// separated the seam is already where a timeout belongs.
/// </summary>
public interface IDecisionSupportGateway
{
    Task<DecisionSupportResult> EvaluateAsync(PharmacyOrder order, CancellationToken cancellationToken);
}

public sealed class DecisionSupportGateway(
    IApplicationDbContext dbContext, ILogger<DecisionSupportGateway> logger) : IDecisionSupportGateway
{
    /// <summary>How long pharmacy waits for the knowledge source before calling the check degraded.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public async Task<DecisionSupportResult> EvaluateAsync(PharmacyOrder order, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        try
        {
            var alerts = await dbContext.ClinicalAlerts.AsNoTracking()
                .Where(a => a.PatientId == order.PatientId
                            && a.RelatedEntityType == "MedicationOrder"
                            && a.RelatedEntityId == order.MedicationOrderId)
                .Take(50)
                .ToListAsync(timeout.Token);

            var findings = alerts
                .Select(a => new DecisionSupportFinding(
                    a.Id,
                    KindOf(a.AlertType),
                    IssueTypeOf(a.AlertType),
                    SeverityOf(a.Severity),
                    a.Message,
                    a.Recommendation,
                    a.Source,
                    a.RuleVersion.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    a.Status == ClinicalAlertStatus.Overridden))
                .ToList();

            // The source's own version, as far as pharmacy can see it: the highest rule version it
            // answered with. Better than nothing, and honest about being derived.
            var knowledgeVersion = alerts.Count == 0
                ? null
                : alerts.Max(a => a.RuleVersion).ToString(System.Globalization.CultureInfo.InvariantCulture);

            return new DecisionSupportResult(CdsKnowledgeSourceStatus.Available, knowledgeVersion, findings);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Decision support did not answer within {Timeout} for pharmacy order {OrderId}; the verification is degraded.",
                Timeout, order.Id);

            return DecisionSupportResult.Degraded(
                CdsKnowledgeSourceStatus.TimedOut, $"The knowledge source did not answer within {Timeout.TotalSeconds:0} seconds.");
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception, "Decision support failed for pharmacy order {OrderId}; the verification is degraded.", order.Id);

            return DecisionSupportResult.Degraded(
                CdsKnowledgeSourceStatus.Unavailable, "The knowledge source could not be reached.");
        }
    }

    /// <summary>The EMR's alert types, in pharmacy's governance vocabulary.</summary>
    public static CdsRuleKind KindOf(ClinicalAlertType type) => type switch
    {
        ClinicalAlertType.AllergyWarning or ClinicalAlertType.AllergyCrossReactivity => CdsRuleKind.Allergy,
        ClinicalAlertType.DrugInteraction => CdsRuleKind.Interaction,
        ClinicalAlertType.DoseOutOfRange => CdsRuleKind.DoseRange,
        ClinicalAlertType.DuplicateOrder or ClinicalAlertType.DuplicateTherapeuticClass => CdsRuleKind.DuplicateTherapy,
        _ => CdsRuleKind.Monitoring,
    };

    public static VerificationIssueType IssueTypeOf(ClinicalAlertType type) => type switch
    {
        ClinicalAlertType.AllergyWarning or ClinicalAlertType.AllergyCrossReactivity => VerificationIssueType.Allergy,
        ClinicalAlertType.DrugInteraction => VerificationIssueType.DrugInteraction,
        ClinicalAlertType.DoseOutOfRange => VerificationIssueType.DoseOutOfRange,
        ClinicalAlertType.DuplicateOrder or ClinicalAlertType.DuplicateTherapeuticClass => VerificationIssueType.DuplicateTherapy,
        _ => VerificationIssueType.Other,
    };

    public static VerificationIssueSeverity SeverityOf(ClinicalAlertSeverity severity) => severity switch
    {
        ClinicalAlertSeverity.Critical => VerificationIssueSeverity.Contraindicated,
        ClinicalAlertSeverity.Warning => VerificationIssueSeverity.Significant,
        ClinicalAlertSeverity.Info => VerificationIssueSeverity.Informational,
        _ => VerificationIssueSeverity.Informational,
    };
}
