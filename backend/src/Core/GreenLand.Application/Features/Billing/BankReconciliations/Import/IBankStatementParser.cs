namespace GreenLand.Application.Features.Billing.BankReconciliations.Import;

/// <summary>One row parsed out of an imported bank statement file (spec §35), before it becomes a
/// real <c>BankStatementLine</c> -- <see cref="Amount"/> is signed from the bank's own point of
/// view (positive = deposit/credit, negative = withdrawal/debit), the same convention
/// <c>AddBankStatementLineCommand</c>'s manual-entry path already uses.</summary>
public sealed record ParsedBankStatementLine(DateOnly TransactionDate, string? Description, decimal Amount, string? ReferenceNumber);

/// <summary>A pluggable bank statement file format parser (spec §35's own "design an extensible
/// parser" instruction) -- <see cref="CsvBankStatementParser"/> and <see cref="ExcelBankStatementParser"/>
/// are the implementations so far; OFX, QIF, and live Bank API import are spec-listed but not built,
/// each a straightforward new <see cref="IBankStatementParser"/> implementation, resolved by
/// <see cref="Format"/> from <c>IEnumerable&lt;IBankStatementParser&gt;</c> the way the other two
/// already are, so <c>ImportBankStatementLinesCommandHandler</c>'s own logic never changes.</summary>
public interface IBankStatementParser
{
    string Format { get; }

    /// <summary>For a text format (CSV) this is the file's own text; for a binary format (Excel) it
    /// is the file's bytes, Base64-encoded -- <see cref="IBankStatementParser"/> stays a single
    /// string-in-rows-out seam regardless of the underlying file shape.</summary>
    IReadOnlyList<ParsedBankStatementLine> Parse(string content);
}
