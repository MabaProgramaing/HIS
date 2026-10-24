using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Export;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Security;
using GreenLand.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GreenLand.API.Middleware;

/// <summary>
/// Turns any inventory, pharmacy or billing list response into a CSV file when the request says
/// <c>?format=csv</c>. A billing report shaped as a header with <c>Lines</c> exports those lines. Billing
/// exports additionally need <c>billing:reports:export</c> (spec §199): being able to see a report is not the
/// right to take a copy away.
///
/// The action runs exactly as it does for the screen -- same query, same permission, same facility
/// scope -- and <c>ExportCollectBehavior</c> has already widened a cursor-paged result to the whole
/// set. What is left is serialisation. A row type with a column map (HIS-051/069) is written by
/// <see cref="CsvExportWriter"/> with headers and enum cells in the language of <c>Accept-Language</c>
/// (Arabic or English); one without falls back to the rows' public scalar properties with humanised
/// English headers. Either way: RFC 4180 quoting, UTF-8 with a BOM so Excel reads Arabic as Arabic,
/// and one audit event per export naming the endpoint and row count.
/// </summary>
public sealed class CsvExportResultFilter(IAuditService auditService, ICurrentUserService currentUser, IExportColumnMapRegistry maps) : IAsyncResultFilter
{
    private static readonly Encoding Utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var request = context.HttpContext.Request;

        var module = request.Path.Value?.Contains("/inventory/", StringComparison.OrdinalIgnoreCase) == true ? "inventory"
            : request.Path.Value?.Contains("/pharmacy/", StringComparison.OrdinalIgnoreCase) == true ? "pharmacy"
            : request.Path.Value?.Contains("/billing/", StringComparison.OrdinalIgnoreCase) == true ? "billing"
            : request.Path.Value?.Contains("/app-users", StringComparison.OrdinalIgnoreCase) == true ? "shared"
            : request.Path.Value?.Contains("/roles", StringComparison.OrdinalIgnoreCase) == true ? "shared"
            : null;

        if (!string.Equals(request.Query[ExportModeAccessor.FormatParameter], ExportModeAccessor.CsvFormat, StringComparison.OrdinalIgnoreCase)
            || !request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            || module is null
            || context.Result is not ObjectResult { Value: { } value } objectResult
            || objectResult.StatusCode is >= 400)
        {
            await next();
            return;
        }

        if (module == "billing" && !currentUser.HasPermission(SensitiveFinancialPermissions.ExportFinancialData))
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Export.Forbidden",
                Detail = "Exporting billing data needs the Export Financial Data permission.",
            })
            { StatusCode = StatusCodes.Status403Forbidden };

            await next();
            return;
        }

        var rows = Rows(value);

        if (rows is null)
        {
            await next();
            return;
        }

        var language = ExportLanguage.FromAcceptLanguage(request.Headers.AcceptLanguage.ToString());
        var (name, csv) = Serialise(rows, request.Path.Value!, module, language);

        var eventType = module switch
        {
            "billing" => AuditEventTypes.BillingExport,
            "shared" => AuditEventTypes.SharedExport,
            _ => AuditEventTypes.InventoryExport,
        };

        await auditService.RecordAsync(
            eventType, AuditResults.Success,
            actorUserId: currentUser.UserId,
            ipAddress: context.HttpContext.Connection.RemoteIpAddress?.ToString(),
            metadata: $"{{\"path\":\"{request.Path.Value}\",\"query\":\"{request.QueryString.Value}\",\"rows\":{rows.Count}}}",
            cancellationToken: context.HttpContext.RequestAborted);

        context.Result = new FileContentResult(Utf8WithBom.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv; charset=utf-8")
        {
            FileDownloadName = $"{name}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv",
        };

        await next();
    }

    /// <summary>The rows inside whatever shape the list returned: a cursor page, an offset page, or a plain list.</summary>
    private static IReadOnlyList<object>? Rows(object value)
    {
        if (value is string)
            return null;

        var type = value.GetType();

        if (type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(CursorPagedResult<>) || type.GetGenericTypeDefinition() == typeof(PagedResult<>)))
            value = type.GetProperty("Items")!.GetValue(value)!;

        if (value is IEnumerable enumerable and not IDictionary)
            return enumerable.Cast<object>().ToList();

        // A report is a header plus its rows; the rows are what a spreadsheet wants.
        if (type.GetProperty("Lines")?.GetValue(value) is IEnumerable lines and not string)
            return lines.Cast<object>().ToList();

        return null;
    }

    private (string Name, string Csv) Serialise(IReadOnlyList<object> rows, string path, string module, string language)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

        // "shared" admin endpoints (app-users, roles, ...) have no path segment named after the module the
        // way /inventory/*, /pharmacy/* and /billing/* do, so the file takes the path's last segment instead.
        var name = module == "shared"
            ? segments.LastOrDefault() ?? "export"
            : segments.SkipWhile(s => !s.Equals(module, StringComparison.OrdinalIgnoreCase)).Skip(1).FirstOrDefault() ?? "export";

        var builder = new StringBuilder();
        var rowType = rows.FirstOrDefault()?.GetType();

        if (rowType is null)
            return (name, string.Empty);

        // The mapped path: the page's columns, in the reader's language.
        if (maps.For(rowType) is { } map)
            return (name, CsvExportWriter.Write(rows, map, language));

        var columns = rowType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0 && IsScalar(p.PropertyType))
            .ToList();

        builder.AppendLine(string.Join(',', columns.Select(c => Quote(Humanise(c.Name)))));

        foreach (var row in rows)
            builder.AppendLine(string.Join(',', columns.Select(c => Quote(Format(c.GetValue(row))))));

        return (name, builder.ToString());
    }

    private static bool IsScalar(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(Guid)
               || type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(DateOnly) || type == typeof(TimeOnly);
    }

    /// <summary>"ExpectedArrivalDate" reads as "Expected Arrival Date"; the DTO name is the column's only documentation.</summary>
    private static string Humanise(string name)
    {
        var builder = new StringBuilder(name.Length + 4);

        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]) && (char.IsLower(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]))))
                builder.Append(' ');

            builder.Append(name[i]);
        }

        return builder.ToString();
    }

    private static string Format(object? value) => value switch
    {
        null => string.Empty,
        DateTimeOffset d => d.ToString("O", CultureInfo.InvariantCulture),
        DateTime d => d.ToString("O", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        TimeOnly t => t.ToString("HH:mm", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    /// <summary>
    /// One cell of the unmapped path, quoted by <see cref="CsvExportWriter.Quote"/>.
    ///
    /// <para>
    /// <b>It delegates rather than implementing the rule again (HIS-193).</b> This method used to be a second
    /// copy of the RFC 4180 logic, identical to the writer's down to its doc comment -- two copies of a rule
    /// held together by two comments that happened to match. Both are reached from this same filter:
    /// <see cref="Serialise"/> hands a row type that has a column map to <see cref="CsvExportWriter.Write"/>,
    /// and falls back to this path for one that does not. So a fix applied to either alone would have left
    /// half the export surface emitting unneutralised formulas.
    /// </para>
    /// </summary>
    public static string Quote(string value) => CsvExportWriter.Quote(value);
}
