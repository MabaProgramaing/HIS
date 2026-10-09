using System.Reflection;
using FluentValidation;
using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Services;
using GreenLand.Application.Features.Billing.BankReconciliations.Import;
using GreenLand.Application.Features.Hr.BusinessRules;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Hr.ComplianceExceptions.Jobs;
using GreenLand.Application.Features.Hr.Notifications;
using GreenLand.Application.Features.Hr.Notifications.Jobs;
using GreenLand.Application.Features.Hr.Privileges;
using GreenLand.Application.Features.Workflow.Engine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GreenLand.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);

            // Order = execution order, outermost first.
            cfg.AddOpenBehavior(typeof(ExceptionHandlingBehavior<,>));
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuthorizationBehavior<,>));
            cfg.AddOpenBehavior(typeof(BudgetControlBehavior<,>));
            cfg.AddOpenBehavior(typeof(ApproverIdentityBehavior<,>));
            cfg.AddOpenBehavior(typeof(RequestedFacilityBehavior<,>));
            cfg.AddOpenBehavior(typeof(ExportCollectBehavior<,>));
            cfg.AddOpenBehavior(typeof(FacilityScopeBehavior<,>));
            cfg.AddOpenBehavior(typeof(BillingDataScopeBehavior<,>));
            cfg.AddOpenBehavior(typeof(WarehouseScopeBehavior<,>));
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(PerformanceBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly);

        services.AddScoped<GreenLand.Application.Features.Integrations.IApiKeyAuthenticator, GreenLand.Application.Features.Integrations.ApiKeyAuthenticator>();
        services.AddSingleton<GreenLand.Application.Features.Integrations.Webhooks.WebhookSigner>();
        services.AddScoped<GreenLand.Application.Features.Billing.Alerts.BillingAlertsBuilder>();
        services.AddScoped<GreenLand.Application.Features.Billing.Notifications.BillingNotificationSender>();
        services.AddScoped<Features.Emr.Appointments.Reminders.AppointmentReminderSender>();
        services.AddScoped<Features.Workflow.QueueTasks.IQueueTaskEscalationPolicy, Features.Emr.NursingTasks.NursingTaskEscalationPolicy>();
        services.AddScoped<GreenLand.Application.Features.Billing.Notifications.BillingNotificationDispatcher>();
        services.AddScoped<GreenLand.Application.Features.Integrations.Webhooks.WebhookDeliveryCleaner>();
        services.AddScoped<GreenLand.Application.Features.Integrations.Webhooks.WebhookDeliveryCleanupJob>();
        // SMS, WhatsApp and push need a provider account. Until one is registered these say so instead of pretending to send;
        // a real provider replaces them (services.Replace) without touching the engine.
        services.TryAddSingleton<GreenLand.Application.Features.Billing.Notifications.ISmsProvider, GreenLand.Application.Features.Billing.Notifications.UnconfiguredSmsProvider>();
        services.TryAddSingleton<GreenLand.Application.Features.Billing.Notifications.IWhatsAppProvider, GreenLand.Application.Features.Billing.Notifications.UnconfiguredWhatsAppProvider>();
        services.TryAddSingleton<GreenLand.Application.Features.Billing.Notifications.IPushProvider, GreenLand.Application.Features.Billing.Notifications.UnconfiguredPushProvider>();
        services.AddScoped<GreenLand.Application.Features.Integrations.Webhooks.WebhookDispatcher>();
        services.AddScoped<ICurrentEmployeeResolver, CurrentEmployeeResolver>();
        services.AddScoped<ICurrentUserFacilityScopeResolver, CurrentUserFacilityScopeResolver>();
        services.AddScoped<IBillingDataScopeResolver, GreenLand.Application.Common.Services.BillingDataScopeResolver>();
        // The transactional outbox seam (HIS-049 inventory, HIS-059 pharmacy): one staging store per
        // request, one publisher, one envelope source per module.
        services.AddScoped<Common.Integration.IOutboxStaging, Common.Integration.OutboxStaging>();
        services.AddScoped<Common.Integration.IDomainEventOutboxPublisher, Common.Integration.DomainEventOutboxPublisher>();
        services.AddSingleton<Common.Integration.IIntegrationEnvelopeSource,
            GreenLand.Application.Features.Inventory.Integration.InventoryEnvelopeSource>();
        services.AddSingleton<Common.Integration.IIntegrationEnvelopeSource,
            GreenLand.Application.Features.Pharmacy.Integration.PharmacyEnvelopeSource>();
        services.AddSingleton<GreenLand.Application.Features.Inventory.Dashboard.Queries.GetNavCounts.NavCountsCache>();
        // Global search (HIS-063): one provider per searchable kind; the handler runs those of the
        // requested module the caller may read. A new module adds providers here and nothing else.
        services.AddScoped<Features.Search.ISearchProvider, Features.Search.ItemSearchProvider>();
        services.AddScoped<Features.Search.ISearchProvider, Features.Search.StockLotSearchProvider>();
        services.AddScoped<Features.Search.ISearchProvider, Features.Search.PurchaseOrderSearchProvider>();
        services.AddScoped<Features.Search.ISearchProvider, Features.Search.GoodsReceiptSearchProvider>();
        services.AddScoped<Features.Search.ISearchProvider, Features.Search.SupplierSearchProvider>();
        services.AddScoped<Features.Search.ISearchProvider, Features.Search.MedicationSearchProvider>();
        services.AddScoped<Features.Search.ISearchProvider, Features.Search.PharmacyOrderSearchProvider>();
        services.AddScoped<Features.Search.ISearchProvider, Features.Search.PatientMedicationProfileSearchProvider>();

        // CSV column maps (HIS-051/069): the API's export filter asks the registry for the row type's map.
        foreach (var map in Features.Inventory.Exports.InventoryExportMaps.All())
            services.AddSingleton(map);

        foreach (var map in Features.Pharmacy.Exports.PharmacyExportMaps.All())
            services.AddSingleton(map);
        services.AddSingleton<Common.Export.IExportColumnMapRegistry, Common.Export.ExportColumnMapRegistry>();
        services.AddScoped<IBusinessRuleEvaluationService, BusinessRuleEvaluationService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IPhysicianClinicalStatusProvider, PhysicianClinicalStatusProvider>();
        services.AddScoped<GreenLand.Application.Features.Inventory.Picking.IPickLotSuggestionService,
            GreenLand.Application.Features.Inventory.Picking.PickLotSuggestionService>();
        services.AddScoped<GreenLand.Application.Features.Inventory.PatientConsumption.IClinicalConsumptionAdapter,
            GreenLand.Application.Features.Inventory.PatientConsumption.ClinicalConsumptionAdapter>();

        // The supported cross-module stock-movement port: Inventory keeps ownership of the ledger
        // while Pharmacy (and any future consumer) initiates movements under its own permission.
        services.AddScoped<IInventoryStockGateway, InventoryStockGateway>();

        // Pharmaceutical acceptance (HIS-077): the policy resolver and the gate lot selection reads.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Acceptance.IPharmaceuticalAcceptancePolicyResolver,
            GreenLand.Application.Features.Pharmacy.Acceptance.PharmaceuticalAcceptancePolicyResolver>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Acceptance.IPharmaceuticalAcceptanceGate,
            GreenLand.Application.Features.Pharmacy.Acceptance.PharmaceuticalAcceptanceGate>();

        // Label templates (HIS-081): which layout a class of label uses, per facility.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Labels.IPharmacyLabelTemplateResolver,
            GreenLand.Application.Features.Pharmacy.Labels.PharmacyLabelTemplateResolver>();

        // Governed decision support (HIS-087): how loudly each kind of finding is shown here, and
        // the seam the knowledge source is asked through -- so "it did not answer" is a value rather
        // than an exception somebody swallows.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Cds.ICdsRuleResolver,
            GreenLand.Application.Features.Pharmacy.Cds.CdsRuleResolver>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Cds.IDecisionSupportGateway,
            GreenLand.Application.Features.Pharmacy.Cds.DecisionSupportGateway>();

        // Dose safety (HIS-088): how old a parameter may be here, per risk class, and the chart
        // evaluated against that -- one answer, used by the verification gate and by the card the
        // pharmacist reads, so the two cannot disagree about whether a weight is usable.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.DoseSafety.IPatientParameterPolicyResolver,
            GreenLand.Application.Features.Pharmacy.DoseSafety.PatientParameterPolicyResolver>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.DoseSafety.IPatientParameterEvaluator,
            GreenLand.Application.Features.Pharmacy.DoseSafety.PatientParameterEvaluator>();

        // Return eligibility (HIS-093): what a facility will and will not put back on the shelf.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Dispensing.IReturnEligibilityPolicyResolver,
            GreenLand.Application.Features.Pharmacy.Dispensing.ReturnEligibilityPolicyResolver>();

        // Service routing (HIS-091): which pharmacy an order belongs to, by rule rather than by
        // whoever happened to pick it up.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Routing.IPharmacyRoutingService,
            GreenLand.Application.Features.Pharmacy.Routing.PharmacyRoutingService>();

        // Antimicrobial stewardship (HIS-089): which antimicrobial levels this hospital polices,
        // how often a course is reviewed and how long it may run before it is an exception.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Stewardship.IAntimicrobialPolicyResolver,
            GreenLand.Application.Features.Pharmacy.Stewardship.AntimicrobialPolicyResolver>();

        // High-alert and LASA governance (HIS-086): what a facility asks for before a risky
        // medicine leaves the counter, and how a look-alike is written on screen.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.HighAlert.IHighAlertPolicyResolver,
            GreenLand.Application.Features.Pharmacy.HighAlert.HighAlertPolicyResolver>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.HighAlert.ILasaAdvisoryReader,
            GreenLand.Application.Features.Pharmacy.HighAlert.LasaAdvisoryReader>();

        // Counselling (HIS-084): when a hand-over may not happen without it.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Pickup.ICounselingPolicyResolver,
            GreenLand.Application.Features.Pharmacy.Pickup.CounselingPolicyResolver>();

        // Outpatient prescriptions (HIS-083): the policy behind refill-too-soon and duplicate
        // checks, and the gate the dispense asks before it fills one.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Outpatient.IOutpatientDispensingPolicyResolver,
            GreenLand.Application.Features.Pharmacy.Outpatient.OutpatientDispensingPolicyResolver>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Outpatient.IOutpatientRefillGate,
            GreenLand.Application.Features.Pharmacy.Outpatient.OutpatientRefillGate>();

        // Pharmacy devices (HIS-115). The adapters are registered as a set and resolved by transport,
        // which is the whole extension point: a site integrating a new machine adds one more
        // IPharmacyDeviceAdapter here and changes nothing else.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Devices.IPharmacyDeviceDispatcher,
            GreenLand.Application.Features.Pharmacy.Devices.PharmacyDeviceDispatcher>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Devices.IPharmacyDeviceAdapter,
            GreenLand.Application.Features.Pharmacy.Devices.FileDropPharmacyDeviceAdapter>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Devices.IPharmacyDeviceAdapter,
            GreenLand.Application.Features.Pharmacy.Devices.SimulatorPharmacyDeviceAdapter>();
        // The HTTP adapter is registered in GreenLand.Infrastructure: it needs a pooled HttpClient,
        // and an adapter in a different assembly from its contract is the point rather than an
        // accident.

        // TPN hard limits (HIS-114): one evaluator, so the worksheet's preview and the refusal that
        // stops a bag being made cannot disagree about whether it is safe.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Compounding.INutritionSafetyEvaluator,
            GreenLand.Application.Features.Pharmacy.Compounding.NutritionSafetyEvaluator>();

        // Oncology protocols (HIS-113): the band evaluator the placement runs, and the gate a
        // chemotherapy release asks about unresolved off-protocol doses.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Oncology.IOncologyDoseBandEvaluator,
            GreenLand.Application.Features.Pharmacy.Oncology.OncologyDoseBandEvaluator>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Oncology.IOncologyProtocolReleaseGate,
            GreenLand.Application.Features.Pharmacy.Oncology.OncologyProtocolReleaseGate>();

        // Environmental monitoring (HIS-112): the gate a preparation release asks about the room it
        // was compounded in.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Environment.IEnvironmentalReleaseGate,
            GreenLand.Application.Features.Pharmacy.Environment.EnvironmentalReleaseGate>();

        // Cold chain (HIS-080): the gate lot selection reads for lots held by an excursion review.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.ColdChain.IColdChainGate,
            GreenLand.Application.Features.Pharmacy.ColdChain.ColdChainGate>();

        // The controlled-drug register posts inside the dispense/return transaction, so it is a
        // scoped collaborator rather than a background projector.
        services.AddScoped<IControlledDrugRegistrar, ControlledDrugRegistrar>();

        // Pharmacy quantities reach the ledger in the item's stock unit; the conversion is one scoped
        // service so a dispense, a return and the form's preview all do the same arithmetic (HIS-071).
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.MedicationCatalog.IPharmacyUnitConversionService,
            GreenLand.Application.Features.Pharmacy.MedicationCatalog.PharmacyUnitConversionService>();

        // Pharmacy stock read models (HIS-072): the availability cache is process-wide and short-lived;
        // the worklist evaluator runs inside the event projector's scope.
        services.AddSingleton<
            GreenLand.Application.Features.Pharmacy.Stock.IPharmacyAvailabilityCache,
            GreenLand.Application.Features.Pharmacy.Stock.PharmacyAvailabilityCache>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Stock.IPharmacyStockWorklistEvaluator,
            GreenLand.Application.Features.Pharmacy.Stock.PharmacyStockWorklistEvaluator>();

        // Lot selection (HIS-073): one evaluation for the suggestion screen and the dispense.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Dispensing.ILotSelectionPolicyResolver,
            GreenLand.Application.Features.Pharmacy.Dispensing.LotSelectionPolicyResolver>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Dispensing.ILotSelectionService,
            GreenLand.Application.Features.Pharmacy.Dispensing.LotSelectionService>();

        // Patient-specific stock reservation (HIS-074): pharmacy decides, Inventory holds.
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Dispensing.IPharmacyReservationPolicyResolver,
            GreenLand.Application.Features.Pharmacy.Dispensing.PharmacyReservationPolicyResolver>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Dispensing.IPharmacyReservationService,
            GreenLand.Application.Features.Pharmacy.Dispensing.PharmacyReservationService>();
        services.AddScoped<GreenLand.Application.Features.Pharmacy.Dispensing.ReleaseExpiredPharmacyReservationsJob>();
        services.AddScoped<GreenLand.Application.Features.Pharmacy.Outpatient.ExpireOutpatientPrescriptionsJob>();

        services.AddSingleton<IBankStatementParser, CsvBankStatementParser>();
        services.AddSingleton<IBankStatementParser, ExcelBankStatementParser>();

        // Hangfire's AspNetCore job activator can construct an unregistered concrete type via its
        // constructor anyway, but registering these explicitly keeps them discoverable here alongside
        // every other Application-layer service instead of relying on that fallback behavior.
        services.AddScoped<CredentialExpiryNotificationJob>();
        services.AddScoped<ContractExpiryNotificationJob>();
        services.AddScoped<GreenLand.Application.Features.Billing.Notifications.BillingNotificationJob>();
        services.AddScoped<GreenLand.Application.Features.Billing.RecurringJournals.RecurringJournalGenerator>();
        services.AddScoped<GreenLand.Application.Features.Billing.RecurringJournals.RecurringJournalJob>();
        services.AddScoped<GreenLand.Application.Features.Billing.RecurringInvoices.RecurringSalesInvoiceGenerator>();
        services.AddScoped<GreenLand.Application.Features.Billing.RecurringInvoices.RecurringSalesInvoiceJob>();
        services.AddScoped<ProbationEndingNotificationJob>();
        services.AddScoped<ComplianceExceptionExpiryJob>();
        services.AddScoped<WorkAuthorizationExpiryNotificationJob>();

        // HIS-212: the TWO MarkExpired stored twins that earned a job -- out of seven declarations, and that
        // ratio is the finding. ComplianceException already had one and Credential is deliberately manual;
        // EmploymentContract, PrivilegeHistory and SupplierQuotation are each recorded as needing NO job,
        // for three different reasons. See the HIS-212 LOG entry for the per-entity table.
        services.AddScoped<Features.Hr.WorkAuthorizations.Jobs.WorkAuthorizationExpiryJob>();
        services.AddScoped<Features.Hr.Offers.Jobs.OfferExpiryJob>();

        services.AddScoped<WorkflowEngine>();
        services.AddScoped<WorkflowTimerProcessor>();
        services.AddScoped<WorkflowEmailDispatcher>();
        services.AddScoped<OutboxDispatcher>();

        // The one derivation of "which stock movements were never journalled" (HIS-156), shared by the
        // list query, the count and the tests so the number and the list cannot disagree.
        services.AddScoped<Features.Billing.InventoryPosting.UnpostedInventoryMovementReader>();

        // The one derivation of "can this recall honestly be closed" (HIS-158), shared by pharmacy's
        // reconciliation query and inventory's close handler so the number that bars closure is the same
        // number in both places.
        services.AddScoped<Features.Pharmacy.Recalls.RecallReconciliationReader>();

        return services;
    }
}
