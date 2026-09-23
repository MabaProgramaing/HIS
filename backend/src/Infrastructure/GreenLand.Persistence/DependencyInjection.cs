using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Persistence.Integration;
using GreenLand.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GreenLand.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("Connection string 'Database' is not configured.");

        services.AddScoped<ChildInsertGuardInterceptor>();
        services.AddScoped<DispenseLineAllocationGuardInterceptor>();
        services.AddScoped<AuditableEntitySaveChangesInterceptor>();
        services.AddScoped<OutboxSavingChangesInterceptor>();
        services.AddScoped<DispatchDomainEventsInterceptor>();

        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null);
                npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
            });

            // Order matters: the outbox interceptor stages rows in SavingChanges from the events the
            // dispatch interceptor clears in SavedChanges (HIS-049). The child-insert guard goes
            // first (HIS-104): it only reads the tracker, and it must read it as the handler left
            // it, so a phantom row is refused before the audit interceptor stamps it and rotates a
            // token on it and before the outbox stages a message announcing a change that will not
            // happen. The dispense-line allocation guard (HIS-144) joins them for the same
            // reason and on the same terms: it reads the tracker and writes nothing to it.
            options.AddInterceptors(
                sp.GetRequiredService<ChildInsertGuardInterceptor>(),
                sp.GetRequiredService<DispenseLineAllocationGuardInterceptor>(),
                sp.GetRequiredService<AuditableEntitySaveChangesInterceptor>(),
                sp.GetRequiredService<OutboxSavingChangesInterceptor>(),
                sp.GetRequiredService<DispatchDomainEventsInterceptor>());
        });

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IInventoryConcurrencyLock, InventoryConcurrencyLock>();
        services.AddScoped<IPatientMergeExecutor, PatientMergeExecutor>();
        services.AddScoped<IDocumentNumberGenerator, DocumentNumberGenerator>();
        services.AddScoped<IIntegrationEventPublisher, InProcessIntegrationEventPublisher>();
        services.AddScoped<IInboxGuard, InboxGuard>();

        // Independent of the request-scoped context above and its ambient transaction/interceptors —
        // used by IAuditService so an audit write survives even when the surrounding operation rolls back.
        // Scoped (not the default Singleton): AddDbContext above already registers a scoped
        // DbContextOptions<ApplicationDbContext>, and a singleton factory can't depend on it.
        services.AddDbContextFactory<ApplicationDbContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null);
                npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
            });
        }, ServiceLifetime.Scoped);

        return services;
    }
}
