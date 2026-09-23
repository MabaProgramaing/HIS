using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>Wraps command execution in a DB transaction. Queries never pass through here.</summary>
public sealed class TransactionBehavior<TRequest, TResponse>(
    IUnitOfWork unitOfWork,
    ILogger<TransactionBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        // Parenthesised because the two readings differ and only one is right: `not` binds tighter than
        // `or`, so this is "not a command, OR opted out" -- skip. Read as "not (a command or opted out)"
        // it would wrap every query in a transaction and leave every opted-out command inside one.
        if (request is (not IBaseCommand) or ISkipTransaction)
            return next(cancellationToken);

        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var response = await next(ct);

            if (!response.IsSuccess)
            {
                logger.LogWarning(
                    "{RequestName} failed with {Error}; rolling back transaction", typeof(TRequest).Name, response.FirstError.Code);
            }

            return response;
        }, cancellationToken);
    }
}
