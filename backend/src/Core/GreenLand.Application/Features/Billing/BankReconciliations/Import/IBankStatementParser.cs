namespace GreenLand.Application.Features.Billing.BankReconciliations.Import;

/// <summary>One row parsed out of an imported bank statement file (spec §35), before it becomes a
/// real <c>BankStatementLine</c> -- <see cref="Amount"/> is signed from the bank's own point of
/// view (positive = deposit/credit, negative = withdrawal/debit), the same convention
/// <c>AddBankStatementLineCommand</c>'s manual-entry path already uses.</summary>
public sealed record ParsedBankStatementLine(DateOnly TransactionDate, string? Description, decimal Amount, string? ReferenceNumber);

/// <summary>A pluggable bank statement file format parser (spec §35's own "design an extensible
/// parser" instruction) -- <see cref="CsvBankStatementParser"/> is the only implementation this
/// slice; Excel, OFX, QIF, and live Bank API import are spec-listed but not built, each a
/// straightforward new <see cref="IBankStatementParser"/> implementation to add later without
/// touching <c>ImportBankStatementLinesCommandHandler</c> at all.</summary>
public interface IBankStatementParser
{
    string Format { get; }

    IReadOnlyList<ParsedBankStatementLine> Parse(string content);
}
