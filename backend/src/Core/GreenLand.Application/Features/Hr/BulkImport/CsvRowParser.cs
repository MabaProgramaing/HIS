using System.Globalization;

namespace GreenLand.Application.Features.Hr.BulkImport;

/// <summary>Tiny, shared cell-reading helpers for every bulk-importer row mapper -- each throws
/// <see cref="CsvRowParsingException"/> naming the offending column, caught once at the top of the mapper's
/// own method. Not a general CSV framework -- just the handful of scalar reads every mapper under this
/// feature actually needs.</summary>
public static class CsvRowParser
{
    public static string GetRequired(IReadOnlyDictionary<string, string> row, string column)
    {
        if (!row.TryGetValue(column, out var value) || string.IsNullOrWhiteSpace(value))
            throw new CsvRowParsingException($"Column '{column}' is required.");

        return value.Trim();
    }

    public static string? GetOptional(IReadOnlyDictionary<string, string> row, string column) =>
        row.TryGetValue(column, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

    public static TEnum ParseRequiredEnum<TEnum>(IReadOnlyDictionary<string, string> row, string column) where TEnum : struct, Enum
    {
        var raw = GetRequired(row, column);

        if (!Enum.TryParse<TEnum>(raw, ignoreCase: true, out var value))
            throw new CsvRowParsingException($"Column '{column}' value '{raw}' is not a valid {typeof(TEnum).Name}.");

        return value;
    }

    public static decimal ParseRequiredDecimal(IReadOnlyDictionary<string, string> row, string column)
    {
        var raw = GetRequired(row, column);

        if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            throw new CsvRowParsingException($"Column '{column}' value '{raw}' is not a valid number.");

        return value;
    }

    public static decimal? ParseOptionalDecimal(IReadOnlyDictionary<string, string> row, string column)
    {
        var raw = GetOptional(row, column);

        if (raw is null)
            return null;

        if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            throw new CsvRowParsingException($"Column '{column}' value '{raw}' is not a valid number.");

        return value;
    }

    public static int ParseRequiredInt(IReadOnlyDictionary<string, string> row, string column)
    {
        var raw = GetRequired(row, column);

        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            throw new CsvRowParsingException($"Column '{column}' value '{raw}' is not a valid whole number.");

        return value;
    }

    public static int? ParseOptionalInt(IReadOnlyDictionary<string, string> row, string column)
    {
        var raw = GetOptional(row, column);

        if (raw is null)
            return null;

        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            throw new CsvRowParsingException($"Column '{column}' value '{raw}' is not a valid whole number.");

        return value;
    }

    public static DateOnly ParseRequiredDate(IReadOnlyDictionary<string, string> row, string column)
    {
        var raw = GetRequired(row, column);

        if (!DateOnly.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
            throw new CsvRowParsingException($"Column '{column}' value '{raw}' is not a valid date (expected YYYY-MM-DD).");

        return value;
    }

    public static DateOnly? ParseOptionalDate(IReadOnlyDictionary<string, string> row, string column)
    {
        var raw = GetOptional(row, column);

        if (raw is null)
            return null;

        if (!DateOnly.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
            throw new CsvRowParsingException($"Column '{column}' value '{raw}' is not a valid date (expected YYYY-MM-DD).");

        return value;
    }
}
