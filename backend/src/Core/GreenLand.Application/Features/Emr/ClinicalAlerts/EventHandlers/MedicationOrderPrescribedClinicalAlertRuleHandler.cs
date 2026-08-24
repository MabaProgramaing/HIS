using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.EventHandlers;

/// <summary>
/// Clinical decision-support rule evaluation (spec §61/§62), reacting to the existing Phase-8
/// MedicationOrderPrescribedDomainEvent rather than touching PrescribeMedicationCommandHandler --
/// purely additive, same pattern every timeline projection handler already uses. Only 2 of the
/// spec's 9 "potential rules" are implemented here; the rest would require fabricating real
/// pharmacological/clinical knowledge this project doesn't have (see PHASE_17 blueprint §2 for
/// the full reasoning per rule). Both rules are deliberately naive and say so in the alert
/// recommendation text -- this is NOT a substitute for pharmacist/clinician review.
/// </summary>
public sealed class MedicationOrderPrescribedClinicalAlertRuleHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<MedicationOrderPrescribedDomainEvent>>
{
    private const int RuleVersion = 1;

    public async Task Handle(DomainEventNotification<MedicationOrderPrescribedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        await EvaluateAllergyWarning(domainEvent, cancellationToken);
        await EvaluateDuplicateOrder(domainEvent, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task EvaluateAllergyWarning(MedicationOrderPrescribedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        var activeAllergens = await dbContext.Allergies.AsNoTracking()
            .Where(a => a.PatientId == domainEvent.PatientId && a.Status == AllergyStatus.Active)
            .Select(a => a.Allergen)
            .ToListAsync(cancellationToken);

        var matchedAllergen = activeAllergens.FirstOrDefault(allergen =>
            domainEvent.MedicationName.Contains(allergen, StringComparison.OrdinalIgnoreCase)
            || allergen.Contains(domainEvent.MedicationName, StringComparison.OrdinalIgnoreCase));

        if (matchedAllergen is null)
            return;

        var alert = ClinicalAlert.Create(
            domainEvent.PatientId,
            ClinicalAlertType.AllergyWarning,
            ClinicalAlertSeverity.Critical,
            $"'{domainEvent.MedicationName}' was prescribed and text-matches the patient's recorded allergy to '{matchedAllergen}'.",
            nameof(MedicationOrderPrescribedClinicalAlertRuleHandler),
            RuleVersion,
            recommendation: "Verify with the prescriber before administration. This is a naive name match, not a pharmacological cross-reactivity check.",
            relatedEntityType: nameof(MedicationOrder),
            relatedEntityId: domainEvent.MedicationOrderId);

        dbContext.ClinicalAlerts.Add(alert);
    }

    private async Task EvaluateDuplicateOrder(MedicationOrderPrescribedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        var medicationNameUpper = domainEvent.MedicationName.ToUpper();

        var hasDuplicate = await dbContext.MedicationOrders.AsNoTracking()
            .AnyAsync(m => m.PatientId == domainEvent.PatientId
                && m.Id != domainEvent.MedicationOrderId
                && m.Status == MedicationOrderStatus.Active
                && m.MedicationName.ToUpper() == medicationNameUpper, cancellationToken);

        if (!hasDuplicate)
            return;

        var alert = ClinicalAlert.Create(
            domainEvent.PatientId,
            ClinicalAlertType.DuplicateOrder,
            ClinicalAlertSeverity.Warning,
            $"Patient already has another active medication order for '{domainEvent.MedicationName}'.",
            nameof(MedicationOrderPrescribedClinicalAlertRuleHandler),
            RuleVersion,
            recommendation: "Confirm this is not an unintentional duplicate prescription.",
            relatedEntityType: nameof(MedicationOrder),
            relatedEntityId: domainEvent.MedicationOrderId);

        dbContext.ClinicalAlerts.Add(alert);
    }
}
