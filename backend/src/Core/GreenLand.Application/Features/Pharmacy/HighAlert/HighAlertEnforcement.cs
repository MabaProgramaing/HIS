using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Pharmacy.Authorization;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.HighAlert;

/// <summary>
/// One line's medicine, as the controls need to see it. Its own type rather than the dispense
/// feature's private row, so the evaluator can be read and tested without the handler.
/// </summary>
public sealed record HighAlertProduct(
    Guid MedicationProductId, Guid MedicationConceptId, bool IsControlled, bool IsHazardous, bool IsHighAlert);

/// <summary>One control that was required and not performed, on its way to the override registry.</summary>
public sealed record HighAlertOverrideTaken(
    Guid MedicationConceptId,
    HighAlertMedicationClass MedicationClass,
    HighAlertControl Control,
    Guid ReasonItemId);

/// <summary>What the evaluation concluded: nothing to record, or these overrides to write down.</summary>
public sealed record HighAlertControlOutcome(IReadOnlyList<HighAlertOverrideTaken> Overrides);

/// <summary>
/// The §21 controls at the dispensing boundary (HIS-086).
///
/// Before this, the rule was one line in the product loader: high-alert, controlled or hazardous
/// needed a second pharmacist, full stop. That is now the <em>built-in default</em> rather than the
/// law, so a facility can ask for a barcode on look-alikes and a signature on chemotherapy without
/// the code choosing for it — and can allow a documented override where its own risk assessment says
/// an absolute block would only teach people to work around the system.
///
/// Kept as a static evaluator rather than an injected service: the finalize handler already holds
/// the context, and one more constructor dependency would ripple through every test that builds it.
/// </summary>
public static class HighAlertEnforcement
{
    /// <summary>The coded reasons for proceeding without a control the policy asked for.</summary>
    public const string OverrideReasonCatalog = "reason-high-alert-override";

    public static async Task<Result<HighAlertControlOutcome>> EvaluateAsync(
        IApplicationDbContext dbContext,
        IHighAlertPolicyResolver policies,
        FinalizeDispenseCommand request,
        PharmacyOrder order,
        PharmacyLocation location,
        IReadOnlyCollection<HighAlertProduct> products,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var facilityId = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == location.WarehouseId)
            .Select(w => w.FacilityId)
            .FirstOrDefaultAsync(cancellationToken);

        var rules = await policies.ResolveAllAsync(facilityId, cancellationToken);

        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var lookAlikes = await LasaGate.LiveLookAlikeConceptsAsync(
            dbContext, products.Select(p => p.MedicationConceptId).ToList(), today, facilityId, cancellationToken);

        var barcodeConfirmed = (request.BarcodeConfirmedProductIds ?? []).ToHashSet();
        var lookAlikeConfirmed = (request.LookAlikeConfirmedProductIds ?? []).ToHashSet();

        var hasIndependentCheck = request.CheckedByUserId is not null;

        // A workflow approval is HIS-085's: an approved authorization request standing on this order.
        var hasWorkflowApproval = await PharmacyAuthorizationGate.IsAuthorizedAsync(dbContext, order.Id, cancellationToken);

        var overrides = new List<HighAlertOverrideTaken>();
        var overrideReasonChecked = false;

        foreach (var product in products)
        {
            var classes = HighAlertRules.ClassesOf(
                product.IsHighAlert, product.IsControlled, product.IsHazardous,
                lookAlikes.Contains(product.MedicationConceptId));

            foreach (var medicationClass in classes)
            {
                var rule = rules[medicationClass];

                if (HighAlertRules.IsSatisfied(
                        rule.Control,
                        hasIndependentCheck,
                        barcodeConfirmed.Contains(product.MedicationProductId),
                        hasWorkflowApproval,
                        lookAlikeConfirmed.Contains(product.MedicationProductId)))
                {
                    continue;
                }

                if (!rule.AllowOverride || request.HighAlertOverrideReasonItemId is not { } reasonItemId)
                    return Result.Failure<HighAlertControlOutcome>(Refusal(medicationClass, rule.Control, rule.AllowOverride));

                if (!overrideReasonChecked)
                {
                    var valid = await dbContext.ClinicalCatalogItems.AsNoTracking()
                        .AnyAsync(
                            i => i.Id == reasonItemId && i.IsActive
                                 && dbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == OverrideReasonCatalog),
                            cancellationToken);

                    if (!valid)
                    {
                        return Result.Failure<HighAlertControlOutcome>(Error.Validation(
                            "Dispense.InvalidHighAlertOverrideReason", "Choose a high-alert override reason from the catalogue."));
                    }

                    overrideReasonChecked = true;
                }

                overrides.Add(new HighAlertOverrideTaken(
                    product.MedicationConceptId, medicationClass, rule.Control, reasonItemId));
            }
        }

        return Result.Success(new HighAlertControlOutcome(overrides));
    }

    /// <summary>
    /// The refusal names the control and, where the policy allows one, says an override exists. A
    /// refusal that hides the way through is how a pharmacist ends up telephoning somebody.
    /// </summary>
    private static Error Refusal(HighAlertMedicationClass medicationClass, HighAlertControl control, bool allowOverride)
    {
        var what = control switch
        {
            HighAlertControl.IndependentDoubleCheck => "an independent double check by a second pharmacist",
            HighAlertControl.BarcodeConfirmation => "the product barcode to be scanned and matched",
            HighAlertControl.WorkflowApproval => "an approved authorization request for this order",
            HighAlertControl.ExplicitConfirmation => "confirmation of which look-alike medicine is meant",
            _ => "an additional check",
        };

        var code = control is HighAlertControl.IndependentDoubleCheck
            ? "Dispense.DoubleCheckRequired"
            : $"Dispense.{control}Required";

        var suffix = allowOverride ? " Record an override reason to proceed without it." : string.Empty;

        return Error.Validation(code, $"This {Describe(medicationClass)} medication requires {what}.{suffix}");
    }

    private static string Describe(HighAlertMedicationClass medicationClass) => medicationClass switch
    {
        HighAlertMedicationClass.HighAlert => "high-alert",
        HighAlertMedicationClass.Controlled => "controlled",
        HighAlertMedicationClass.Hazardous => "hazardous",
        HighAlertMedicationClass.LookAlikeSoundAlike => "look-alike",
        _ => "governed",
    };
}
