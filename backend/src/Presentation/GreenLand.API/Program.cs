using GreenLand.API.Authentication;
using System.Net;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Asp.Versioning;
using GreenLand.API.Middleware;
using GreenLand.Application.Common.Configuration;
using GreenLand.Application;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.ComplianceExceptions.Jobs;
using GreenLand.Application.Features.Hr.Employees.Jobs;
using GreenLand.Application.Features.Hr.Notifications.Jobs;
using GreenLand.Application.Features.Hr.OrgUnits.Jobs;
using GreenLand.Application.Features.Hr.Positions.Jobs;
using GreenLand.Identity;
using GreenLand.Infrastructure;
using GreenLand.Infrastructure.Services;
using GreenLand.Persistence;
using GreenLand.Persistence.Seed;
using Hangfire;
using Hangfire.Dashboard;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithThreadId()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.WithMachineName()
        .Enrich.WithThreadId()
        .WriteTo.Console());

    var connectionString = builder.Configuration.GetConnectionString("Database")!;
    var redisConnectionString = builder.Configuration.GetConnectionString("Redis")!;

    var sessionSecuritySettings = builder.Configuration.GetSection(SessionSecuritySettings.SectionName).Get<SessionSecuritySettings>()
        ?? new SessionSecuritySettings();

    // Trust ASP.NET Core's own ForwardedHeadersMiddleware to walk and validate the proxy chain
    // (see SessionSecuritySettings) rather than reading X-Forwarded-For by hand anywhere. This must
    // be configured before the app is built and run early in the pipeline (below), ahead of
    // anything that reads HttpContext.Connection.RemoteIpAddress.
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();

        foreach (var proxy in sessionSecuritySettings.TrustedProxies)
            options.KnownProxies.Add(IPAddress.Parse(proxy));

        foreach (var network in sessionSecuritySettings.TrustedNetworks)
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    });

    builder.Services.AddApplication();
    // Pharmacy policy numbers (spec §35): how old a weight or a lab may be before verification refuses
    // to lean on it. Defaults live on the options class; a hospital overrides them under "Pharmacy".
    builder.Services.Configure<GreenLand.Application.Features.Pharmacy.Verification.PharmacyOptions>(
        builder.Configuration.GetSection(GreenLand.Application.Features.Pharmacy.Verification.PharmacyOptions.SectionName));
    builder.Services.AddPersistence(builder.Configuration);
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddIdentity(builder.Configuration, builder.Environment.EnvironmentName);
    builder.Services.AddApiKeyAuthentication();
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton<GreenLand.API.Middleware.ApiKeyRateLimiter>();

    // Outbound webhooks (spec §98). The signing key comes from configuration; with none set the feature stays off
    // rather than signing with a default anyone could guess.
    builder.Services.Configure<GreenLand.Application.Features.Integrations.Webhooks.WebhookOptions>(
        builder.Configuration.GetSection(GreenLand.Application.Features.Integrations.Webhooks.WebhookOptions.SectionName));

    builder.Services.AddHttpClient(GreenLand.API.Services.HttpWebhookSender.ClientName)
        .ConfigurePrimaryHttpMessageHandler(serviceProvider =>
        {
            var allowLocalTargets = serviceProvider
                .GetRequiredService<Microsoft.Extensions.Options.IOptions<GreenLand.Application.Features.Integrations.Webhooks.WebhookOptions>>()
                .Value.AllowLocalTargets;

            return new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false,
                ConnectTimeout = TimeSpan.FromSeconds(10),
                ConnectCallback = (context, cancellationToken) =>
                    GreenLand.API.Services.HttpWebhookSender.ConnectAsync(context, allowLocalTargets, cancellationToken),
            };
        });

    builder.Services.AddTransient<GreenLand.Application.Features.Integrations.Webhooks.IWebhookSender, GreenLand.API.Services.HttpWebhookSender>();

    builder.Services.AddControllers(options =>
        {
            // Any inventory list answers as a CSV file when asked with ?format=csv -- see CsvExportResultFilter.
            options.Filters.Add<GreenLand.API.Middleware.CsvExportResultFilter>();
        })
        .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        foreach (var xmlFile in Directory.GetFiles(AppContext.BaseDirectory, "GreenLand.*.xml"))
            options.IncludeXmlComments(xmlFile);
    });
    builder.Services.AddOpenApi();

    builder.Services.AddApiVersioning(options =>
        {
            options.DefaultApiVersion = new ApiVersion(1.0);
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ReportApiVersions = true;
        })
        .AddApiExplorer(options =>
        {
            options.GroupNameFormat = "'v'VVV";
            options.SubstituteApiVersionInUrl = true;
        });

    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    builder.Services.AddSingleton<GreenLand.Application.Common.HealthChecks.IWorkflowHeartbeat, GreenLand.Application.Common.HealthChecks.WorkflowHeartbeat>();

    builder.Services.AddHealthChecks()
        .AddNpgSql(connectionString, name: "postgresql", tags: ["ready"])
        .AddRedis(redisConnectionString, name: "redis", tags: ["ready"])
        .AddCheck<GreenLand.Application.Common.HealthChecks.OutboxHealthCheck>("outbox", tags: ["ready"])
        .AddCheck<GreenLand.Application.Common.HealthChecks.WorkflowEmailHeartbeatHealthCheck>("workflow-email", tags: ["ready"])
        .AddCheck<GreenLand.Application.Common.HealthChecks.WorkflowTimerHeartbeatHealthCheck>("workflow-timer", tags: ["ready"])
        .AddCheck<GreenLand.Application.Common.HealthChecks.AttendanceRecalculationBacklogHealthCheck>("attendance-recalculation-backlog", tags: ["ready"])
        // The three sweeps that could previously die silently (HIS-165). Tagged "ready" because that is
        // where the deploy already looks -- a check nothing queries is a check nobody is kept honest by.
        .AddCheck<GreenLand.Application.Common.HealthChecks.ReservationExpiryHeartbeatHealthCheck>("reservation-expiry-sweep", tags: ["ready"])
        .AddCheck<GreenLand.Application.Common.HealthChecks.FirstDoseSweepHeartbeatHealthCheck>("first-dose-sweep", tags: ["ready"])
        .AddCheck<GreenLand.Application.Common.HealthChecks.StockExpiryHeartbeatHealthCheck>("stock-expiry-sweep", tags: ["ready"])
        .AddCheck<GreenLand.Application.Common.HealthChecks.AppointmentReminderHeartbeatHealthCheck>(
            GreenLand.Application.Common.HealthChecks.AppointmentReminderHeartbeatHealthCheck.JobName, tags: ["ready"])
        .AddCheck<GreenLand.Application.Common.HealthChecks.QueueTaskEscalationHeartbeatHealthCheck>(
            GreenLand.Application.Common.HealthChecks.QueueTaskEscalationHeartbeatHealthCheck.JobName, tags: ["ready"])
        .AddCheck<GreenLand.Application.Common.HealthChecks.WebhookDeliveryHeartbeatHealthCheck>(
            GreenLand.Application.Common.HealthChecks.WebhookDeliveryHeartbeatHealthCheck.JobName, tags: ["ready"]);

    builder.Services.AddResponseCompression(options =>
    {
        options.EnableForHttps = true;
    });

    builder.Services.AddCors(options =>
    {
        // HIS-204: the localhost fallback is a DEVELOPMENT convenience, not the production policy. It used
        // to be both, because Cors:AllowedOrigins is defined nowhere -- so the one origin production
        // trusted was a developer's Angular dev server. CorsOrigins.Resolve holds the decision and is
        // tested; see its own comment for why Production gets an empty list rather than a startup failure.
        var origins = CorsOrigins.Resolve(
            builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>(),
            builder.Environment.IsDevelopment());

        // The default policy is still registered even when it trusts nobody: UseCors() throws without one,
        // and an empty origin list is the honest expression of "no cross-origin caller is allowed".
        options.AddDefaultPolicy(policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
    });

    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = GreenLand.API.Middleware.CredentialRateLimiting.OnRejected;

        // Credential endpoints (login, MFA verify, forgot/reset password, passkey login): 10/min per IP
        // here, and 5/min per identifier chained into the global limiter below -- see CredentialRateLimiting.
        options.AddPolicy(GreenLand.API.Middleware.CredentialRateLimiting.PolicyName,
            GreenLand.API.Middleware.CredentialRateLimiting.PerIpPartition);

        options.AddPolicy("per-user", httpContext => RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.Identity?.Name ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromMinutes(1)
            }));

        var perIp = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 300,
                    Window = TimeSpan.FromMinutes(1)
                }));

        options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
            perIp, GreenLand.API.Middleware.CredentialRateLimiting.PerIdentifierLimiter());
    });

    builder.Services.AddHangfire(config => config
        .UsePostgreSqlStorage(options => options.UseNpgsqlConnection(connectionString)));

    builder.Services.AddHangfireServer();

    builder.Services.AddHostedService<GreenLand.API.Services.WorkflowTimerHostedService>();

    builder.Services.AddHostedService<GreenLand.API.Services.WorkflowEmailHostedService>();

    builder.Services.AddHostedService<GreenLand.API.Services.OutboxDispatcherHostedService>();

    builder.Services.AddHostedService<GreenLand.API.Services.WebhookDeliveryHostedService>();

    builder.Services.AddHostedService<GreenLand.API.Services.ReservationExpiryHostedService>();
    builder.Services.AddHostedService<GreenLand.API.Services.FirstDoseSweepHostedService>();

    builder.Services.AddHostedService<GreenLand.API.Services.StockExpiryHostedService>();

    builder.Services.AddHostedService<GreenLand.API.Services.AppointmentReminderHostedService>();
    builder.Services.AddHostedService<GreenLand.API.Services.QueueTaskEscalationHostedService>();

    builder.Services.AddHostedService<GreenLand.API.Services.ReferenceDataBootstrapper>();

    builder.Services.AddOpenTelemetry()
        .ConfigureResource(resource => resource.AddService("GreenLand.API"))
        .WithTracing(tracing => tracing
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddConsoleExporter())
        .WithMetrics(metrics => metrics
            .AddAspNetCoreInstrumentation()
            .AddRuntimeInstrumentation()
            .AddConsoleExporter());

    var app = builder.Build();

    // Fail-safe, not fail-closed: an unconfigured trusted-proxy list in Production means
    // ForwardedHeadersMiddleware trusts nothing and IP resolution silently falls back to today's
    // behavior (the direct peer, i.e. the nginx container) rather than crash-looping a live
    // deployment whose Program.cs already migrates the database unconditionally on every boot.
    if (app.Environment.IsProduction() && sessionSecuritySettings.TrustedProxies.Length == 0 && sessionSecuritySettings.TrustedNetworks.Length == 0)
    {
        Log.Warning(
            "SessionSecurity:TrustedProxies/TrustedNetworks are not configured in Production -- " +
            "forwarded client IPs will not be trusted, and session/audit records will show the " +
            "reverse proxy's address instead of the real client IP.");
    }

    app.UseForwardedHeaders();

    using (var scope = app.Services.CreateScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Every environment, not just Development: nothing in the deploy pipeline applies
        // migrations any other way, and EF's migration lock (__EFMigrationsHistory) makes this
        // safe to run on every boot even with concurrent starts. Matches IdentitySeeder below,
        // which already runs unconditionally for the same reason.
        dbContext.Database.Migrate();

        await IdentitySeeder.SeedAsync(
            dbContext,
            scope.ServiceProvider.GetRequiredService<IPasswordHasher>(),
            app.Configuration,
            scope.ServiceProvider.GetRequiredService<ILogger<Program>>());

        await AnatomicalStructureSeeder.SeedAsync(dbContext);

        await WorkflowDefinitionSeeder.SeedAsync(dbContext);

        await ClinicalReferenceSeeder.SeedAsync(dbContext);

        await PharmacyReferenceSeeder.SeedAsync(dbContext);

        // Only NEWS2 -- the one piece of decision-support knowledge that is a single published
        // table with no editorial content. Drug interactions, allergy cross-reactivity and dose
        // ceilings stay empty until a hospital licenses a source or loads its own through the
        // decision-support import endpoint; see ClinicalKnowledgeSeeder's doc comment.
        await ClinicalKnowledgeSeeder.SeedAsync(dbContext);

        await HrRequestTypeSeeder.SeedAsync(dbContext);

        // Shekel base plus dinar, dollar and euro, so multi-currency works on a fresh install; never
        // touches a currency (or base) that already exists.
        await CurrencySeeder.SeedAsync(dbContext);

        // Who is told about low stock, expiry, excursions and the rest: one group-wide rule per alertable
        // event unless the hospital has already decided otherwise (HIS-041).
        await InventoryAlertRuleSeeder.SeedAsync(dbContext);

        // Two dispense label sizes so the first print on a fresh install has a template (HIS-053).
        await PharmacyLabelTemplateSeeder.SeedAsync(dbContext);

        // The hospital's own building, traced from its architectural plans: floors, every labelled
        // space, and the inpatient wards, rooms and beds. Real structure, not demo data -- additive per
        // code, so the hospital's later changes to a ward or bed are never overwritten.
        await FacilityLayoutSeeder.SeedAsync(dbContext);

        // Demo data, not reference data -- Development only, so a real deployment starts with an
        // empty inventory the hospital populates itself.
        if (app.Environment.IsDevelopment())
        {
            await InventorySeeder.SeedAsync(dbContext);

            // Pharmacy demonstration activity: stock, a ward list, a kit, a queue mid-shift, a
            // controlled register and a recall (HIS-131). It joins this existing gate rather than
            // bringing its own, and refuses Production on its own account too -- a guard that lives
            // only at a call site is one refactor away from not existing.
            await PharmacyDemoSeeder.SeedAsync(dbContext, app.Environment.EnvironmentName);
        }

        // JobStorage.Current is only initialized once Hangfire's own hosted-service machinery has started,
        // which hasn't happened yet at builder.Services.AddHangfire(...) call time above -- registering via
        // the DI-resolved IRecurringJobManager here (rather than the static RecurringJob.AddOrUpdate API)
        // avoids the "Current JobStorage instance has not been initialized yet" startup failure that comes
        // from calling the static API too early.
        var recurringJobManager = scope.ServiceProvider.GetRequiredService<IRecurringJobManager>();

        // Notification Engine scan jobs (spec §102) -- daily is the right cadence for expiry-horizon scans.
        recurringJobManager.AddOrUpdate<CredentialExpiryNotificationJob>(
            "hr-credential-expiry-notifications", job => job.RunAsync(CancellationToken.None), Cron.Daily());
        // Billing notification engine (spec §100-101): early morning, so the day's alerts are in the inbox when people arrive.
        recurringJobManager.AddOrUpdate<GreenLand.Application.Features.Billing.Notifications.BillingNotificationJob>(
            "billing-notifications", job => job.RunAsync(CancellationToken.None), Cron.Daily(6));
        // Recurring journals (spec §82, §177): before the working day, so the day's rent/subscription entries are waiting
        // for review. Safe to re-run -- each occurrence is generated once (spec §164).
        recurringJobManager.AddOrUpdate<GreenLand.Application.Features.Billing.RecurringJournals.RecurringJournalJob>(
            "billing-recurring-journals", job => job.RunAsync(CancellationToken.None), Cron.Daily(2));
        // Recurring sales invoices (spec §82): same idea, half an hour later -- each occurrence raised once (spec §164).
        recurringJobManager.AddOrUpdate<GreenLand.Application.Features.Billing.RecurringInvoices.RecurringSalesInvoiceJob>(
            "billing-recurring-invoices", job => job.RunAsync(CancellationToken.None), "30 2 * * *");

        // Webhook delivery-history cleanup (spec §98): keeps the table bounded once a delivery is old enough that
        // nobody would still be looking at it.
        recurringJobManager.AddOrUpdate<GreenLand.Application.Features.Integrations.Webhooks.WebhookDeliveryCleanupJob>(
            "webhook-delivery-cleanup", job => job.RunAsync(CancellationToken.None), Cron.Daily(7));
        recurringJobManager.AddOrUpdate<ContractExpiryNotificationJob>(
            "hr-contract-expiry-notifications", job => job.RunAsync(CancellationToken.None), Cron.Daily());
        recurringJobManager.AddOrUpdate<ProbationEndingNotificationJob>(
            "hr-probation-ending-notifications", job => job.RunAsync(CancellationToken.None), Cron.Daily());
        recurringJobManager.AddOrUpdate<WorkAuthorizationExpiryNotificationJob>(
            "hr-work-authorization-expiry-notifications", job => job.RunAsync(CancellationToken.None), Cron.Daily());

        // Pharmacy (spec §8.1; HIS-074) -- holds nobody dispensed against within the policy TTL, and holds
        // of orders that closed without a dispense, go back to the shelf every hour.
        recurringJobManager.AddOrUpdate<GreenLand.Application.Features.Pharmacy.Dispensing.ReleaseExpiredPharmacyReservationsJob>(
            "pharmacy-release-expired-reservations", job => job.RunAsync(CancellationToken.None), Cron.Hourly());

        // Pharmacy (HIS-210) -- a prescription whose validity window has closed leaves the active list.
        // Daily rather than hourly: the window closes on a date boundary, so a shorter interval could not
        // find anything the previous run missed. Dispensing is unaffected either way -- the refill gate
        // reads the date, not the status.
        recurringJobManager.AddOrUpdate<GreenLand.Application.Features.Pharmacy.Outpatient.ExpireOutpatientPrescriptionsJob>(
            "pharmacy-expire-outpatient-prescriptions", job => job.RunAsync(CancellationToken.None), Cron.Daily());

        // Pharmacy (spec §11; HIS-076) -- the replenishment worklist is recalculated overnight, so the
        // first pharmacist in reads this morning's stock rather than yesterday's arithmetic.
        recurringJobManager.AddOrUpdate<GreenLand.Application.Features.Pharmacy.Replenishment.PharmacyReplenishmentRecommendationJob>(
            "pharmacy-replenishment-recommendations", job => job.RunAsync(CancellationToken.None), Cron.Daily());

        // Pharmacy (spec §38; HIS-079) -- a sealed cart nobody opens for a year is exactly the one
        // whose adrenaline quietly expires; this is what notices.
        recurringJobManager.AddOrUpdate<GreenLand.Application.Features.Pharmacy.Kits.KitExpirySweepJob>(
            "pharmacy-kit-expiry-sweep", job => job.RunAsync(CancellationToken.None), Cron.Daily());

        // Compliance Exceptions (spec §209) -- daily automatic expiry of exceptions past their ExpirationDate.
        recurringJobManager.AddOrUpdate<ComplianceExceptionExpiryJob>(
            "hr-compliance-exception-expiry", job => job.RunAsync(CancellationToken.None), Cron.Daily());

        // HIS-212: the same automatic-expiry path as the job above, for the TWO other MarkExpired stored
        // twins that earned one. Daily for the same reason it is: each window closes on a date boundary, so a
        // shorter interval could not find anything the previous run missed.
        //
        // A lapsed work permit read as Active silently passed the compliance-dashboard check that exists to
        // catch it, and an offer past its expiry date could still be accepted. EmploymentContract,
        // PrivilegeHistory and SupplierQuotation deliberately get NO job, for three different reasons -- see
        // the HIS-212 LOG entry for the per-entity table.
        recurringJobManager.AddOrUpdate<GreenLand.Application.Features.Hr.WorkAuthorizations.Jobs.WorkAuthorizationExpiryJob>(
            "hr-work-authorization-expiry", job => job.RunAsync(CancellationToken.None), Cron.Daily());

        recurringJobManager.AddOrUpdate<GreenLand.Application.Features.Hr.Offers.Jobs.OfferExpiryJob>(
            "hr-offer-expiry", job => job.RunAsync(CancellationToken.None), Cron.Daily());

        // P1 gap-analysis finding: a future-dated hire now starts PreHire (see HireEmployeeCommandHandler)
        // -- this is what actually brings them onto Active once the hire date arrives, gated by the same
        // mandatory-onboarding check every other activation goes through.
        recurringJobManager.AddOrUpdate<ActivatePreHireEmployeesJob>(
            "hr-activate-pre-hire-employees", job => job.RunAsync(CancellationToken.None), Cron.Daily());

        // P1 gap-analysis finding: opens PositionStatus.Future positions once their effective date arrives
        // (see Position.ScheduleForFuture / CreatePositionCommandHandler).
        recurringJobManager.AddOrUpdate<OpenFuturePositionsJob>(
            "hr-open-future-positions", job => job.RunAsync(CancellationToken.None), Cron.Daily());

        // P1 gap-analysis finding: applies an OrgUnit move scheduled via MoveOrgUnitCommand's EffectiveDate
        // once that date arrives (see OrgUnitParentHistory / MoveOrgUnitCommandHandler).
        recurringJobManager.AddOrUpdate<ApplyScheduledOrgUnitMovesJob>(
            "hr-apply-scheduled-org-unit-moves", job => job.RunAsync(CancellationToken.None), Cron.Daily());
    }

    app.UseSerilogRequestLogging();
    app.UseExceptionHandler();

    if (!app.Environment.IsDevelopment())
        app.UseHttpsRedirection();

    app.UseResponseCompression();
    app.UseCors();
    // Before the limiter: it reads the identifier the per-identifier bucket is keyed on.
    app.UseMiddleware<GreenLand.API.Middleware.CredentialIdentifierMiddleware>();
    app.UseRateLimiter();

    app.UseAuthentication();
    app.UseMiddleware<GreenLand.API.Middleware.ApiKeyContainmentMiddleware>();
    app.UseMiddleware<GreenLand.API.Middleware.ApiKeyRateLimitMiddleware>();
    app.UseAuthorization();

    if (app.Environment.IsDevelopment())
    {
        // The browser fetches the document without a bearer token, so under the fallback policy
        // (HIS-148) the UI would load and then fail to read its own schema. This opens nothing in a
        // real deployment: the whole block is Development-only and the endpoint is not mapped at all
        // anywhere else.
        app.MapOpenApi().AllowAnonymous();
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.MapControllers();

    // AllowAnonymous is REQUIRED here, not a convenience (HIS-148). The authorization fallback policy
    // added in this task makes any endpoint that declares nothing require an authenticated user, and
    // health probes carry no token: deploy.yml waits on
    // `curl -sf http://localhost:8080/health/ready` from inside the container, and a container
    // orchestrator's liveness probe is the same. Without this the fallback would turn every deploy's
    // readiness gate into a 401 and the rollout would never complete.
    //
    // What they expose is deliberately almost nothing: /health/live runs no checks at all
    // (`Predicate = _ => false`) and /health/ready runs only those tagged "ready", and both answer
    // with a status word rather than the check details.
    app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        Predicate = _ => false
    }).AllowAnonymous();

    app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains("ready")
    }).AllowAnonymous();

    // The dashboard exposes eleven recurring jobs' arguments, history and trigger/requeue/delete
    // controls, and was mounted with no options at all (HIS-203). The application's FallbackPolicy does not
    // reach it: that governs endpoints routed through ASP.NET authorization, and this is middleware with
    // its own mechanism.
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        Authorization = [new HangfireDashboardAuthorizationFilter()],
    });

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "GreenLand.API failed to start");
}
finally
{
    Log.CloseAndFlush();
}
