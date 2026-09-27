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
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(PerformanceBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly);

        services.AddScoped<GreenLand.Application.Features.Integrations.IApiKeyAuthenticator, GreenLand.Application.Features.Integrations.ApiKeyAuthenticator>();
        services.AddSingleton<GreenLand.Application.Features.Integrations.Webhooks.WebhookSigner>();
        services.AddScoped<GreenLand.Application.Features.Billing.Alerts.BillingAlertsBuilder>();
        services.AddScoped<GreenLand.Application.Features.Billing.Notifications.BillingNotificationSender>();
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
        services.AddSingleton<GreenLand.Application.Features.Inventory.Dashboard.Queries.GetNavCounts.NavCountsCache>();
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

        // The controlled-drug register posts inside the dispense/return transaction, so it is a
        // scoped collaborator rather than a background projector.
        services.AddScoped<IControlledDrugRegistrar, ControlledDrugRegistrar>();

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

        services.AddScoped<WorkflowEngine>();
        services.AddScoped<WorkflowTimerProcessor>();
        services.AddScoped<WorkflowEmailDispatcher>();
        services.AddScoped<OutboxDispatcher>();

        return services;
    }
}
