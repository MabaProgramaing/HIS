using ClosedXML.Excel;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Import;

/// <summary>Parses the same statement shape <see cref="CsvBankStatementParser"/> does -- a header
/// row followed by Date/Description/Amount/ReferenceNumber columns -- out of the first worksheet
/// of an .xlsx workbook. <see cref="Parse"/> takes the workbook's bytes Base64-encoded, since
/// <see cref="IBankStatementParser"/> is a single string-in seam shared with the text-based CSV
/// parser. A date or amount cell can be typed (an Excel date serial, a numeric cell) or plain text
/// (someone pasted the statement in as strings) -- both are accepted.</summary>
public sealed class ExcelBankStatementParser : IBankStatementParser
{
    public string Format => "Excel";

    public IReadOnlyList<ParsedBankStatementLine> Parse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Excel content is empty.", nameof(content));

        byte[] bytes;

        try
        {
            bytes = Convert.FromBase64String(content);
        }
        catch (FormatException)
        {
            throw new ArgumentException("Excel content is not valid Base64.", nameof(content));
        }

        using var stream = new MemoryStream(bytes);
        XLWorkbook workbook;

        try
        {
            workbook = new XLWorkbook(stream);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new FormatException("Could not read this file as an Excel workbook.", ex);
        }

        using var _ = workbook;

        var worksheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new ArgumentException("The workbook has no worksheets.", nameof(content));

        var rows = worksheet.RowsUsed().ToList();

        if (rows.Count == 0)
            throw new ArgumentException("The worksheet has no rows.", nameof(content));

        var hasHeader = rows[0].Cell(1).GetString().Trim().StartsWith("Date", StringComparison.OrdinalIgnoreCase);
        var dataRows = hasHeader ? rows.Skip(1).ToList() : rows;

        if (dataRows.Count == 0)
            throw new ArgumentException("The worksheet has a header but no data rows.", nameof(content));

        var result = new List<ParsedBankStatementLine>(dataRows.Count);
        var rowNumber = hasHeader ? 1 : 0;

        foreach (var row in dataRows)
        {
            rowNumber++;

            if (!TryReadDate(row.Cell(1), out var transactionDate))
                throw new FormatException($"Row {rowNumber}: '{row.Cell(1).GetString()}' is not a valid date (expected a date or YYYY-MM-DD text).");

            var description = row.Cell(2).GetString().Trim();

            if (!TryReadAmount(row.Cell(3), out var amount))
                throw new FormatException($"Row {rowNumber}: '{row.Cell(3).GetString()}' is not a valid amount.");

            var referenceNumber = row.Cell(4).GetString().Trim();

            result.Add(new ParsedBankStatementLine(
                transactionDate,
                string.IsNullOrWhiteSpace(description) ? null : description,
                amount,
                string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber));
        }

        return result;
    }

    private static bool TryReadDate(IXLCell cell, out DateOnly date)
    {
        if (cell.DataType == XLDataType.DateTime)
        {
            date = DateOnly.FromDateTime(cell.GetDateTime());
            return true;
        }

        return DateOnly.TryParse(cell.GetString().Trim(), out date);
    }

    private static bool TryReadAmount(IXLCell cell, out decimal amount)
    {
        if (cell.DataType == XLDataType.Number)
        {
            amount = cell.GetValue<decimal>();
            return true;
        }

        return decimal.TryParse(cell.GetString().Trim(), out amount);
    }
}
