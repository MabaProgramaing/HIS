using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Emr.MedicationOrders;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.EventHandlers;

/// <summary>
/// Clinical decision support after prescribing (spec §61, §62). The checks themselves live in
/// <see cref="PrescribingCheckEvaluator"/>, shared with the prescribing preflight -- the warning a
/// prescriber sees while typing and the alert that lands on the chart come from one implementation
/// and can never disagree. This handler's job is only to turn the findings into chart alerts, so
/// what was known at prescribing time stays on the record even when the prescriber overrode it.
///
/// Nothing here entitles anyone to read the absence of an alert as clearance.
/// </summary>
public sealed class MedicationOrderPrescribedClinicalAlertRuleHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<MedicationOrderPrescribedDomainEvent>>
{
    private const int RuleVersion = 3;
    private const string Source = nameof(MedicationOrderPrescribedClinicalAlertRuleHandler);

    public async Task Handle(DomainEventNotification<MedicationOrderPrescribedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var order = await dbContext.MedicationOrders.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == domainEvent.MedicationOrderId, cancellationToken);

        if (order is null)
            return;

        var proposal = new PrescriptionProposal(
            order.PatientId,
            order.MedicationDefinitionId,
            order.MedicationName,
            order.DoseValue,
            order.DoseUnitItemId,
            order.Route,
            ExcludeOrderId: order.Id);

        var findings = await PrescribingCheckEvaluator.EvaluateAsync(dbContext, proposal, cancellationToken);

        foreach (var finding in findings)
        {
            dbContext.ClinicalAlerts.Add(ClinicalAlert.Create(
                order.PatientId,
                Enum.Parse<ClinicalAlertType>(finding.Type),
                Enum.Parse<ClinicalAlertSeverity>(finding.Severity),
                finding.Message,
                Source,
                RuleVersion,
                recommendation: finding.Recommendation,
                relatedEntityType: nameof(MedicationOrder),
                relatedEntityId: order.Id));
        }

        if (findings.Count > 0)
            await dbContext.SaveChangesAsync(cancellationToken);
    }
}
