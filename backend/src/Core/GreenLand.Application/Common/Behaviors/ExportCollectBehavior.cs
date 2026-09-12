using System.Reflection;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>
/// For an export (<see cref="IExportModeAccessor.IsExport"/>), turns a page of a cursor-paged list
/// into the whole list: the first page comes from the ordinary handler, every further page from
/// re-sending the same query positioned after the last row -- so filters, ordering and facility
/// scope are exactly what the screen used. Capped so a careless click cannot pull a whole ledger
/// through the API; past the cap the export is refused rather than truncated, since a silently
/// short file is worse than no file.
/// </summary>
/// <summary>The limits of <see cref="ExportCollectBehavior{TRequest,TResponse}"/>, shared with the API layer.</summary>
public static class ExportLimits
{
    public const int MaxRows = 50_000;

    /// <summary>Rows per re-sent page. Large enough to keep the round-trips few, small enough to stay inside every page-size limit.</summary>
    public const int CollectPageSize = 1_000;

    public const string TooLargeCode = "Export.TooLarge";
}

public sealed class ExportCollectBehavior<TRequest, TResponse>(IExportModeAccessor exportMode, ISender sender)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{

    // The re-sent pages travel through this same behaviour; they must not each start collecting.
    private static readonly AsyncLocal<bool> Collecting = new();

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (!exportMode.IsExport || Collecting.Value || request is not IKeysetPagedQuery paged)
            return await next(cancellationToken);

        var pagedType = typeof(TResponse).IsGenericType && typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>)
            ? typeof(TResponse).GetGenericArguments()[0]
            : null;

        if (pagedType is null || !pagedType.IsGenericType || pagedType.GetGenericTypeDefinition() != typeof(CursorPagedResult<>))
            return await next(cancellationToken);

        var itemType = pagedType.GetGenericArguments()[0];
        var collect = typeof(ExportCollectBehavior<TRequest, TResponse>)
            .GetMethod(nameof(CollectAsync), BindingFlags.NonPublic | BindingFlags.Instance)!
            .MakeGenericMethod(itemType);

        Collecting.Value = true;

        try
        {
            return await (Task<TResponse>)collect.Invoke(this, [paged, cancellationToken])!;
        }
        finally
        {
            Collecting.Value = false;
        }
    }

    private async Task<TResponse> CollectAsync<TItem>(IKeysetPagedQuery first, CancellationToken cancellationToken)
    {
        var items = new List<TItem>();
        Guid? cursor = first.AfterId;

        while (true)
        {
            var page = (IRequest<Result<CursorPagedResult<TItem>>>)first.WithPage(cursor, ExportLimits.CollectPageSize);
            var result = await sender.Send(page, cancellationToken);

            if (result.IsFailure)
                return (TResponse)(object)result;

            items.AddRange(result.Value.Items);

            if (items.Count > ExportLimits.MaxRows)
            {
                return (TResponse)(object)Result.Failure<CursorPagedResult<TItem>>(Error.Validation(
                    ExportLimits.TooLargeCode, $"The export would exceed {ExportLimits.MaxRows:N0} rows; narrow the filters."));
            }

            if (result.Value.NextCursor is not { } next)
                return (TResponse)(object)Result.Success(new CursorPagedResult<TItem>(items, null, items.Count));

            cursor = next;
        }
    }
}
