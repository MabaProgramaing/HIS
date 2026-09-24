using System.Globalization;
using System.Reflection;
using System.Text;

namespace GreenLand.Application.Common.Export;

/// <summary>One CSV column: the DTO property it reads, its header in each language, and how a value is written.</summary>
public sealed record ExportColumn(string Key, string En, string Ar, Func<object?, string, string> Format)
{
    public string Header(string language) => language == ExportLanguage.Arabic ? Ar : En;
}

public static class ExportLanguage
{
    public const string Arabic = "ar";
    public const string English = "en";

    /// <summary>The language an <c>Accept-Language</c> header asks for: Arabic when it leads with ar, English otherwise.</summary>
    public static string FromAcceptLanguage(string? header)
    {
        if (string.IsNullOrWhiteSpace(header))
            return English;

        var first = header.Split(',')[0].Trim();
        return first.StartsWith("ar", StringComparison.OrdinalIgnoreCase) ? Arabic : English;
    }
}

/// <summary>What a CSV export of one row type looks like: the columns, in the order the page shows them.</summary>
public interface IExportColumnMap
{
    Type RowType { get; }

    IReadOnlyList<ExportColumn> Columns { get; }
}

/// <summary>
/// The column map for a row DTO (HIS-051/069). Built by reflection over the DTO's scalar properties in
/// declaration order -- the same order the page shows -- with the header labels looked up in
/// <see cref="ExportLabels"/>, so a new column on a DTO needs a label or the guard test fails, and a
/// column can never be dropped silently. A map may exclude columns that are not a spreadsheet's
/// business (raw ids) and override a label where the shared word does not fit.
/// </summary>
public sealed class ExportColumnMap<TRow> : IExportColumnMap
{
    private ExportColumnMap(IReadOnlyList<ExportColumn> columns) => Columns = columns;

    public Type RowType => typeof(TRow);

    public IReadOnlyList<ExportColumn> Columns { get; }

    /// <summary>Every scalar property of the row, bar the excluded ones, labelled from the catalogue (overrides first).</summary>
    public static ExportColumnMap<TRow> Reflect(IReadOnlyDictionary<string, (string En, string Ar)>? overrides = null, params string[] exclude)
    {
        var columns = ScalarProperties(typeof(TRow))
            .Where(p => !exclude.Contains(p.Name))
            .Select(p =>
            {
                var (en, ar) = overrides is not null && overrides.TryGetValue(p.Name, out var label)
                    ? label
                    : ExportLabels.Header(p.Name);
                var property = p;
                return new ExportColumn(p.Name, en, ar, (row, language) => ExportValues.Format(property.GetValue(row), language));
            })
            .ToList();

        return new ExportColumnMap<TRow>(columns);
    }

    public static IReadOnlyList<PropertyInfo> ScalarProperties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0 && ExportValues.IsScalar(p.PropertyType))
            .ToList();
}

/// <summary>How a cell is written: dates the way each language reads them, enums by their label, the rest invariant.</summary>
public static class ExportValues
{
    public static bool IsScalar(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(Guid)
               || type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(DateOnly) || type == typeof(TimeOnly);
    }

    public static string Format(object? value, string language)
    {
        var arabic = language == ExportLanguage.Arabic;
        return value switch
        {
            null => string.Empty,
            bool b => arabic ? (b ? "نعم" : "لا") : (b ? "Yes" : "No"),
            Enum e => ExportLabels.Enum(e, language),
            DateTimeOffset d => arabic ? d.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : d.ToString("O", CultureInfo.InvariantCulture),
            DateTime d => arabic ? d.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : d.ToString("O", CultureInfo.InvariantCulture),
            DateOnly d => arabic ? d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TimeOnly t => t.ToString("HH:mm", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty,
        };
    }
}

/// <summary>
/// The CSV itself: RFC 4180 quoting, one header row in the requested language, UTF-8 with a BOM so
/// Excel reads Arabic as Arabic. Cells are never reversed -- a right-to-left reader's spreadsheet
/// does that itself.
/// </summary>
public static class CsvExportWriter
{
    public static readonly Encoding Utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    public static string Write(IEnumerable<object> rows, IExportColumnMap map, string language)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',', map.Columns.Select(c => Quote(c.Header(language)))));

        foreach (var row in rows)
            builder.AppendLine(string.Join(',', map.Columns.Select(c => Quote(c.Format(row, language)))));

        return builder.ToString();
    }

    public static byte[] Bytes(string csv) => Utf8WithBom.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();

    /// <summary>The four characters a spreadsheet treats as the start of a formula when it opens a CSV.</summary>
    private static readonly char[] FormulaLeaders = ['=', '+', '-', '@'];

    /// <summary>
    /// One cell, RFC 4180 quoted and safe to open in a spreadsheet.
    ///
    /// <para>
    /// <b>RFC 4180 (unchanged):</b> quote when the value carries a comma, a quote or a line break; double the
    /// quotes inside. An ordinary value is still emitted byte-for-byte as it was.
    /// </para>
    ///
    /// <para>
    /// <b>Formula neutralisation (HIS-193).</b> A cell whose text begins <c>=</c>, <c>+</c>, <c>-</c> or
    /// <c>@</c> is evaluated as a formula by Excel, LibreOffice and Sheets when the file is opened, and the
    /// exported columns come from reflection over whatever the DTO carries -- supplier names, item
    /// descriptions, free-text notes. Such a cell gets a leading apostrophe, which every spreadsheet reads as
    /// "the rest of this is text" and does not display.
    /// </para>
    ///
    /// <para>
    /// <b>Why not simply force the quoted form.</b> Quoting is a CSV-level construct: the reader strips the
    /// quotes first and evaluates what is inside, so <c>"=1+1"</c> is still a formula. Quoting makes a value
    /// parse correctly; it does nothing about what the spreadsheet then does with it.
    /// </para>
    ///
    /// <para>
    /// <b>Why a number is left alone.</b> By the time a value reaches here it is already text, so the guard
    /// cannot ask what it meant -- and a blanket rule would turn every negative number in every financial
    /// export (<c>-1234.56</c>: a variance, a credit, an adjustment) into a text cell that will not sum. A
    /// value that parses as an invariant number is therefore emitted unchanged. Nothing is lost by it: a
    /// formula payload carries an operator, a function name or a reference, none of which parse as a number.
    /// </para>
    /// </summary>
    public static string Quote(string value)
    {
        if (NeedsFormulaGuard(value))
            value = "'" + value;

        if (value.IndexOfAny([',', '"', '\n', '\r']) < 0)
            return value;

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static bool NeedsFormulaGuard(string value) =>
        value.Length > 0
        && Array.IndexOf(FormulaLeaders, value[0]) >= 0
        && !decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
}

/// <summary>Where the API asks "is there a map for this row type"; a list without one exports with humanised English headers as before.</summary>
public interface IExportColumnMapRegistry
{
    IExportColumnMap? For(Type rowType);

    IReadOnlyCollection<IExportColumnMap> All { get; }
}

public sealed class ExportColumnMapRegistry(IEnumerable<IExportColumnMap> maps) : IExportColumnMapRegistry
{
    private readonly Dictionary<Type, IExportColumnMap> _maps = maps.ToDictionary(m => m.RowType);

    public IExportColumnMap? For(Type rowType) => _maps.GetValueOrDefault(rowType);

    public IReadOnlyCollection<IExportColumnMap> All => _maps.Values;
}
