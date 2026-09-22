using ClosedXML.Excel;
using GreenLand.Application.Features.Billing.BankReconciliations.Import;

namespace GreenLand.Application.Tests.Features.Billing.BankReconciliations;

/// <summary>Mirrors <see cref="CsvBankStatementParserTests"/> row-for-row -- same statement shape, same
/// rules, a different file format underneath.</summary>
public class ExcelBankStatementParserTests
{
    private static ExcelBankStatementParser CreateParser() => new();

    /// <summary>Builds a one-sheet workbook from literal cell values (typed, not text, the way a
    /// person exporting from their bank actually would) and returns it Base64-encoded, the shape
    /// <see cref="IBankStatementParser.Parse"/> expects for a binary format.</summary>
    private static string Workbook(params object?[][] rows)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Statement");

        for (var r = 0; r < rows.Length; r++)
        for (var c = 0; c < rows[r].Length; c++)
        {
            var cell = worksheet.Cell(r + 1, c + 1);

            switch (rows[r][c])
            {
                case null: break;
                case DateOnly date: cell.Value = date.ToDateTime(TimeOnly.MinValue); break;
                case decimal amount: cell.Value = amount; break;
                case string text: cell.Value = text; break;
            }
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return Convert.ToBase64String(stream.ToArray());
    }

    [Fact]
    public void Parse_ValidWorkbookWithHeader_ParsesEveryRow()
    {
        var workbook = Workbook(
            ["Date", "Description", "Amount", "ReferenceNumber"],
            [new DateOnly(2026, 1, 15), "Deposit", 500.00m, "REF1"],
            [new DateOnly(2026, 1, 20), "Withdrawal", -120.50m, "REF2"]);

        var result = CreateParser().Parse(workbook);

        Assert.Equal(2, result.Count);
        Assert.Equal(new DateOnly(2026, 1, 15), result[0].TransactionDate);
        Assert.Equal("Deposit", result[0].Description);
        Assert.Equal(500.00m, result[0].Amount);
        Assert.Equal("REF1", result[0].ReferenceNumber);
        Assert.Equal(-120.50m, result[1].Amount);
    }

    [Fact]
    public void Parse_DatesAndAmountsAsPlainText_AreStillAccepted()
    {
        var workbook = Workbook(
            ["Date", "Description", "Amount", "ReferenceNumber"],
            ["2026-01-15", "Deposit", "500.00", "REF1"]);

        var result = CreateParser().Parse(workbook);

        Assert.Equal(new DateOnly(2026, 1, 15), result[0].TransactionDate);
        Assert.Equal(500.00m, result[0].Amount);
    }

    [Fact]
    public void Parse_NoHeaderRow_StillParsesEveryRowAsData()
    {
        var workbook = Workbook([new DateOnly(2026, 1, 15), "Deposit", 500.00m, "REF1"]);

        var result = CreateParser().Parse(workbook);

        Assert.Single(result);
        Assert.Equal(500.00m, result[0].Amount);
    }

    [Fact]
    public void Parse_MissingOptionalReferenceNumber_LeavesItNull()
    {
        var workbook = Workbook(
            ["Date", "Description", "Amount"],
            [new DateOnly(2026, 1, 15), "Deposit", 500.00m]);

        var result = CreateParser().Parse(workbook);

        Assert.Null(result[0].ReferenceNumber);
    }

    [Fact]
    public void Parse_BlankDescription_LeavesItNull()
    {
        var workbook = Workbook(
            ["Date", "Description", "Amount"],
            [new DateOnly(2026, 1, 15), " ", 500.00m]);

        var result = CreateParser().Parse(workbook);

        Assert.Null(result[0].Description);
    }

    [Fact]
    public void Parse_EmptyContent_Throws() =>
        Assert.Throws<ArgumentException>(() => CreateParser().Parse(""));

    [Fact]
    public void Parse_NotValidBase64_Throws() =>
        Assert.Throws<ArgumentException>(() => CreateParser().Parse("not base64!!"));

    [Fact]
    public void Parse_Base64ButNotAWorkbook_Throws() =>
        Assert.Throws<FormatException>(() => CreateParser().Parse(Convert.ToBase64String("just some bytes"u8.ToArray())));

    [Fact]
    public void Parse_HeaderOnlyNoDataRows_Throws() =>
        Assert.Throws<ArgumentException>(() => CreateParser().Parse(Workbook(["Date", "Description", "Amount", "ReferenceNumber"])));

    [Fact]
    public void Parse_InvalidDate_Throws()
    {
        var workbook = Workbook(
            ["Date", "Description", "Amount"],
            ["not-a-date", "Deposit", 500.00m]);

        Assert.Throws<FormatException>(() => CreateParser().Parse(workbook));
    }

    [Fact]
    public void Parse_InvalidAmount_Throws()
    {
        var workbook = Workbook(
            ["Date", "Description", "Amount"],
            [new DateOnly(2026, 1, 15), "Deposit", "not-a-number"]);

        Assert.Throws<FormatException>(() => CreateParser().Parse(workbook));
    }
}
