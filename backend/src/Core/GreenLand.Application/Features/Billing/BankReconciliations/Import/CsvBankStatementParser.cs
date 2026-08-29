namespace GreenLand.Application.Features.Billing.BankReconciliations.Import;

/// <summary>Parses the simplest common bank-statement CSV shape: a header row followed by
/// <c>Date,Description,Amount,ReferenceNumber</c> rows (Date as <c>YYYY-MM-DD</c>,
/// ReferenceNumber optional). Deliberately no quoted-field/embedded-comma handling -- a real CSV
/// grammar (RFC 4180 quoting, escaped delimiters) is a reasonable follow-up once a real bank's
/// export format demands it, not needed to prove the import pipeline end-to-end.</summary>
public sealed class CsvBankStatementParser : IBankStatementParser
{
    public string Format => "CSV";

    public IReadOnlyList<ParsedBankStatementLine> Parse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("CSV content is empty.", nameof(content));

        var rows = content.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (rows.Length == 0)
            throw new ArgumentException("CSV content has no rows.", nameof(content));

        var hasHeader = rows[0].StartsWith("Date", StringComparison.OrdinalIgnoreCase);
        var dataRows = hasHeader ? rows[1..] : rows;

        if (dataRows.Length == 0)
            throw new ArgumentException("CSV content has a header but no data rows.", nameof(content));

        var result = new List<ParsedBankStatementLine>(dataRows.Length);

        for (var i = 0; i < dataRows.Length; i++)
        {
            var rowNumber = i + (hasHeader ? 2 : 1);
            var fields = dataRows[i].Split(',');

            if (fields.Length < 3)
                throw new FormatException($"Row {rowNumber}: expected at least 3 columns (Date, Description, Amount), got {fields.Length}.");

            if (!DateOnly.TryParse(fields[0].Trim(), out var transactionDate))
                throw new FormatException($"Row {rowNumber}: '{fields[0].Trim()}' is not a valid date (expected YYYY-MM-DD).");

            var description = fields[1].Trim();

            if (!decimal.TryParse(fields[2].Trim(), out var amount))
                throw new FormatException($"Row {rowNumber}: '{fields[2].Trim()}' is not a valid amount.");

            var referenceNumber = fields.Length > 3 ? fields[3].Trim() : null;

            result.Add(new ParsedBankStatementLine(
                transactionDate,
                string.IsNullOrWhiteSpace(description) ? null : description,
                amount,
                string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber));
        }

        return result;
    }
}
