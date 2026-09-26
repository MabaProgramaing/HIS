using GreenLand.Application.Common.Export;

namespace GreenLand.Application.Tests.Features.Shared;

/// <summary>
/// What a spreadsheet does with an exported cell (HIS-193).
///
/// <para>
/// <b>The defect.</b> <see cref="CsvExportWriter.Quote"/> implemented RFC 4180 and nothing else:
/// <c>value.IndexOfAny([',', '"', '\n', '\r'])</c>. A cell beginning <c>=</c>, <c>+</c>, <c>-</c> or <c>@</c>
/// contains none of those four characters, so it was emitted unquoted and unmodified -- and Excel,
/// LibreOffice and Sheets all evaluate such a cell as a formula the moment the file is opened. The exported
/// columns are reflected from whatever the DTO carries, so the set of fields this can reach is not curated.
/// </para>
///
/// <para>
/// <b>The preconditions, stated rather than overclaimed.</b> This needs text somebody outside the
/// organisation influenced to reach an exported field, and a recipient opening the file in a spreadsheet with
/// formula evaluation on. Supplier names and free-text notes are the realistic candidates. The guard ships
/// regardless of how narrow that set looks today, because the choke point is one function and the next DTO
/// added to an export is not audited by anyone.
/// </para>
///
/// <para>
/// <b>The RFC 4180 behaviour is pinned here too, deliberately.</b> A neutralisation that quietly started
/// quoting everything would be a silent change to every exported file, and nothing in the suite would have
/// noticed.
/// </para>
/// </summary>
public class CsvExportFormulaNeutralisationTests
{
    [Fact]
    public void AnEqualsCell_CannotBeEvaluatedAsAFormula()
    {
        Assert.Equal("'=1+1", CsvExportWriter.Quote("=1+1"));
    }

    [Fact]
    public void APlusCell_CannotBeEvaluatedAsAFormula()
    {
        Assert.Equal("'+1+cmd|' /C calc'!A0", CsvExportWriter.Quote("+1+cmd|' /C calc'!A0"));
    }

    [Fact]
    public void AMinusCell_CannotBeEvaluatedAsAFormula()
    {
        // Not a number, so the numeric carve-out below does not apply to it.
        Assert.Equal("'-2+3+cmd|' /C calc'!A0", CsvExportWriter.Quote("-2+3+cmd|' /C calc'!A0"));
    }

    [Fact]
    public void AnAtCell_CannotBeEvaluatedAsAFormula()
    {
        Assert.Equal("'@SUM(1+9)*cmd|' /C calc'!A0", CsvExportWriter.Quote("@SUM(1+9)*cmd|' /C calc'!A0"));
    }

    [Fact]
    public void AnOrdinaryValue_IsByteIdenticalToWhatWasEmittedBefore()
    {
        // The RFC 4180 half, unchanged: no comma, no quote, no line break, so no quoting.
        Assert.Equal("PO-1", CsvExportWriter.Quote("PO-1"));
        Assert.Equal("Amoxicillin 500mg", CsvExportWriter.Quote("Amoxicillin 500mg"));
        Assert.Equal("2026-09-24", CsvExportWriter.Quote("2026-09-24"));
        Assert.Equal(string.Empty, CsvExportWriter.Quote(string.Empty));
    }

    [Fact]
    public void ANegativeNumber_StaysANumber()
    {
        // The reason the guard asks whether the value parses rather than only what it starts with. A blanket
        // rule would turn every variance, credit and adjustment in every financial export into a text cell
        // that will not sum -- a real regression, traded for nothing: a formula payload carries an operator,
        // a function name or a reference, none of which parse as a number.
        Assert.Equal("-1234.56", CsvExportWriter.Quote("-1234.56"));
        Assert.Equal("-5", CsvExportWriter.Quote("-5"));
        Assert.Equal("+3", CsvExportWriter.Quote("+3"));
        Assert.Equal("-1.5E-3", CsvExportWriter.Quote("-1.5E-3"));
    }

    [Fact]
    public void Rfc4180Quoting_StillApplies()
    {
        Assert.Equal("\"a,b\"", CsvExportWriter.Quote("a,b"));
        Assert.Equal("\"say \"\"hi\"\"\"", CsvExportWriter.Quote("say \"hi\""));
        Assert.Equal("\"line\nbreak\"", CsvExportWriter.Quote("line\nbreak"));
        Assert.Equal("\"carriage\rreturn\"", CsvExportWriter.Quote("carriage\rreturn"));
    }

    [Fact]
    public void ANeutralisedCellThatAlsoNeedsQuoting_GetsBoth()
    {
        // Order matters: the apostrophe goes inside the quotes, or the reader sees a field that starts with
        // an apostrophe and then a quote, which is not what either rule meant.
        Assert.Equal("\"'=SUM(A1,A2)\"", CsvExportWriter.Quote("=SUM(A1,A2)"));
    }
}
