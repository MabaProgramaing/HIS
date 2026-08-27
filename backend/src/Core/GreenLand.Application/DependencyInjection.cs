using System.Reflection;
using FluentValidation;
using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Workflow.Engine;
using Microsoft.Extensions.DependencyInjection;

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
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(PerformanceBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly);

        services.AddScoped<WorkflowEngine>();
        services.AddScoped<WorkflowTimerProcessor>();
        services.AddScoped<WorkflowEmailDispatcher>();
        services.AddScoped<OutboxDispatcher>();

        return services;
    }
}
