using MediatR;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>
/// Outermost pipeline stage. Only truly unexpected exceptions reach here — expected business
/// failures (validation, not-found, conflict) are represented as a failed Result, not thrown.
/// Logs and rethrows so the API's global exception middleware can map it to a ProblemDetails response.
/// </summary>
public sealed class ExceptionHandlingBehavior<TRequest, TResponse>(ILogger<ExceptionHandlingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        try
        {
            return await next(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Unhandled exception while processing {RequestName}", typeof(TRequest).Name);
            throw;
        }
    }
}
