using GreenLand.Application.Features.Billing.BankReconciliations.Import;

namespace GreenLand.Application.Tests.Features.Billing.BankReconciliations;

public class CsvBankStatementParserTests
{
    private static CsvBankStatementParser CreateParser() => new();

    [Fact]
    public void Parse_ValidCsvWithHeader_ParsesEveryRow()
    {
        var csv = "Date,Description,Amount,ReferenceNumber\n2026-01-15,Deposit,500.00,REF1\n2026-01-20,Withdrawal,-120.50,REF2";

        var result = CreateParser().Parse(csv);

        Assert.Equal(2, result.Count);
        Assert.Equal(new DateOnly(2026, 1, 15), result[0].TransactionDate);
        Assert.Equal("Deposit", result[0].Description);
        Assert.Equal(500.00m, result[0].Amount);
        Assert.Equal("REF1", result[0].ReferenceNumber);
        Assert.Equal(-120.50m, result[1].Amount);
    }

    [Fact]
    public void Parse_NoHeaderRow_StillParsesEveryRowAsData()
    {
        var csv = "2026-01-15,Deposit,500.00,REF1";

        var result = CreateParser().Parse(csv);

        Assert.Single(result);
        Assert.Equal(500.00m, result[0].Amount);
    }

    [Fact]
    public void Parse_MissingOptionalReferenceNumber_LeavesItNull()
    {
        var csv = "Date,Description,Amount\n2026-01-15,Deposit,500.00";

        var result = CreateParser().Parse(csv);

        Assert.Null(result[0].ReferenceNumber);
    }

    [Fact]
    public void Parse_BlankDescription_LeavesItNull()
    {
        var csv = "Date,Description,Amount\n2026-01-15, ,500.00";

        var result = CreateParser().Parse(csv);

        Assert.Null(result[0].Description);
    }

    [Fact]
    public void Parse_EmptyContent_Throws() =>
        Assert.Throws<ArgumentException>(() => CreateParser().Parse(""));

    [Fact]
    public void Parse_HeaderOnlyNoDataRows_Throws() =>
        Assert.Throws<ArgumentException>(() => CreateParser().Parse("Date,Description,Amount,ReferenceNumber"));

    [Fact]
    public void Parse_TooFewColumns_Throws() =>
        Assert.Throws<FormatException>(() => CreateParser().Parse("Date,Description,Amount\n2026-01-15,Deposit"));

    [Fact]
    public void Parse_InvalidDate_Throws() =>
        Assert.Throws<FormatException>(() => CreateParser().Parse("Date,Description,Amount\nnot-a-date,Deposit,500.00"));

    [Fact]
    public void Parse_InvalidAmount_Throws() =>
        Assert.Throws<FormatException>(() => CreateParser().Parse("Date,Description,Amount\n2026-01-15,Deposit,not-a-number"));
}
