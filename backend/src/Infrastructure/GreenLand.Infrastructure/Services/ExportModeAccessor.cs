using GreenLand.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GreenLand.Infrastructure.Services;

/// <summary><c>?format=csv</c> on the current request means "the whole result set, as a file".</summary>
public sealed class ExportModeAccessor(IHttpContextAccessor httpContextAccessor) : IExportModeAccessor
{
    public const string FormatParameter = "format";

    public const string CsvFormat = "csv";

    public bool IsExport =>
        string.Equals(httpContextAccessor.HttpContext?.Request.Query[FormatParameter], CsvFormat, StringComparison.OrdinalIgnoreCase);
}
