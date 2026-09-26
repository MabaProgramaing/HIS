using GreenLand.Persistence;
using GreenLand.Persistence.Seed;

namespace GreenLand.API.Services;

/// <summary>
/// Loads the bundled clinical reference datasets — ICD-10-CM, CVX, the WHO growth standards —
/// once, shortly after the API starts serving.
///
/// Deliberately not part of the startup seeding block. Those seeders write a few hundred rows and
/// finish in a moment; this one writes about a hundred thousand on its first run, and the deploy
/// pipeline gives /health/ready 150 seconds before it calls the deployment failed. Loading a
/// terminology is not a reason to fail a deploy, and an EMR whose diagnosis catalog is still
/// filling is more useful than one that will not start.
///
/// After the first run the cost is one indexed lookup per dataset, so this stays cheap on every
/// restart. It runs once and exits rather than polling: there is nothing to watch for.
/// </summary>
public sealed class ReferenceDataBootstrapper(
    IServiceScopeFactory scopeFactory,
    ILogger<ReferenceDataBootstrapper> logger) : BackgroundService
{
    /// <summary>
    /// Long enough for the app to answer its first health check before a bulk insert starts
    /// competing with it for the connection pool.
    /// </summary>
    private static readonly TimeSpan StartupGrace = TimeSpan.FromSeconds(20);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(StartupGrace, stoppingToken);

            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            await ReferenceDatasetSeeder.LoadAsync(dbContext, logger, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Shutting down mid-load is safe: loading is additive and resumes where it left off,
            // because a dataset is only marked current once every one of its rows is in.
        }
        catch (Exception exception)
        {
            // A terminology that failed to load must not take the API down with it. The next
            // restart retries; until then the catalog holds whatever the startup seeders wrote.
            logger.LogError(exception, "Loading the bundled reference datasets failed. The API is unaffected and will retry on the next start.");
        }
    }
}
