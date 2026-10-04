using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Infrastructure.Repositories;
using GreenLand.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace GreenLand.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var redisConnectionString = configuration.GetConnectionString("Redis")
            ?? throw new InvalidOperationException("Connection string 'Redis' is not configured.");

        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnectionString));

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = redisConnectionString;
            options.InstanceName = "greenland:";
        });

        services.AddHttpContextAccessor();

        services.Configure<SessionSecuritySettings>(configuration.GetSection(SessionSecuritySettings.SectionName));
        services.Configure<EmailSettings>(configuration.GetSection(EmailSettings.SectionName));
        services.Configure<SmsGatewaySettings>(configuration.GetSection(SmsGatewaySettings.SectionName));
        services.Configure<StorageSettings>(configuration.GetSection(StorageSettings.SectionName));
        services.Configure<OpenAiSettings>(configuration.GetSection(OpenAiSettings.SectionName));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IRequestedFacilityAccessor, RequestedFacilityAccessor>();
        services.AddScoped<IExportModeAccessor, ExportModeAccessor>();
        services.AddScoped<ICorrelationContext, CorrelationContext>();
        services.AddScoped<IClientNetworkContextResolver, ClientNetworkContextResolver>();
        services.AddSingleton<ISessionSecurityPolicy, SessionSecurityPolicy>();
        services.AddScoped<ICacheService, CacheService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IEmailService, SmtpEmailService>();
        services.AddSingleton<IEmailDeliveryStatus, EmailDeliveryStatus>();

        // Registered after the application's "unconfigured" default, so this one is what resolves. It
        // reports IsConfigured=false until Sms:Url is set, which keeps the unconfigured behaviour.
        services.AddHttpClient(HttpSmsGatewayProvider.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(20));
        services.AddSingleton<GreenLand.Application.Features.Billing.Notifications.ISmsProvider, HttpSmsGatewayProvider>();
        services.AddScoped<IFileStorageService, LocalFileStorageService>();
        services.AddScoped<IDocumentTextExtractor, DocumentTextExtractor>();
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

        // The HTTP pharmacy device adapter (HIS-115). Registered against the same
        // IPharmacyDeviceAdapter set the dispatcher resolves by transport.
        services.AddHttpClient<HttpPharmacyDeviceAdapter>();
        services.AddScoped<
            GreenLand.Application.Features.Pharmacy.Devices.IPharmacyDeviceAdapter>(
                sp => sp.GetRequiredService<HttpPharmacyDeviceAdapter>());

        services.AddHttpClient<IHrInsightsAiService, OpenAiHrInsightsService>(client =>
        {
            client.BaseAddress = new Uri("https://api.openai.com/v1/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        return services;
    }
}
