using GreenLand.Application.Common.Export;
using GreenLand.Application.Features.Inventory.Exports;
using GreenLand.Application.Features.Reports;

namespace GreenLand.Application.Tests.Features.Shared;

/// <summary>
/// The HIS-051 guard (closed by HIS-069): every list the UI exports has a column map, every map covers
/// every scalar column of its row -- so a column can never fall out of the file silently -- and every
/// header has a real Arabic label, not the English copied over. Plus the hub's own promise: a report
/// that exports names a path whose row type has a map.
/// </summary>
public class ExportColumnMapGuardTests
{
    private static readonly ExportColumnMapRegistry Registry = new(InventoryExportMaps.All());

    [Fact]
    public void EveryExportedList_HasAMap_ThatCoversEveryScalarColumn()
    {
        var problems = new List<string>();

        foreach (var (path, rowType) in InventoryExportMaps.ExportedRowTypes)
        {
            var map = Registry.For(rowType);
            if (map is null)
            {
                problems.Add($"{path}: no column map for {rowType.Name}");
                continue;
            }

            var expected = ExportColumnMap<object>.ScalarProperties(rowType).Select(p => p.Name).ToList();
            var missing = expected.Except(map.Columns.Select(c => c.Key)).ToList();
            if (missing.Count > 0)
                problems.Add($"{path}: {rowType.Name} map drops {string.Join(", ", missing)}");
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void EveryHeader_IsLabelledInArabic_NotCopiedFromEnglish()
    {
        var problems = Registry.All
            .SelectMany(m => m.Columns.Select(c => (m.RowType.Name, c)))
            .Where(x => string.IsNullOrWhiteSpace(x.c.Ar) || string.IsNullOrWhiteSpace(x.c.En)
                        || (x.c.Ar == x.c.En && x.c.Ar.Any(char.IsLetter) && !x.c.Ar.Any(ch => ch >= '؀' && ch <= 'ۿ') && x.c.Key != "Gtin"))
            .Select(x => $"{x.Name}.{x.c.Key}: en='{x.c.En}' ar='{x.c.Ar}'")
            .ToList();

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void EveryReportThatExports_PointsAtAMappedList()
    {
        var unmapped = ReportCatalog.All
            .Where(r => r.ExportPath is not null && !InventoryExportMaps.ExportedRowTypes.ContainsKey(r.ExportPath))
            .Select(r => $"{r.Key} → {r.ExportPath}")
            .ToList();

        Assert.True(unmapped.Count == 0, string.Join(Environment.NewLine, unmapped));
        Assert.All(ReportCatalog.All, r => Assert.True(r.Route.StartsWith($"/{r.Module}/"), $"{r.Key} route is outside its module"));
        Assert.Equal(ReportCatalog.All.Count, ReportCatalog.All.Select(r => r.Key).Distinct().Count());
    }

    [Fact]
    public void TheWriter_QuotesPerRfc4180_AndLocalisesCells()
    {
        var map = ExportColumnMap<Row>.Reflect();
        var rows = new object[] { new Row("A, \"quoted\"", Kind.Receipt, new DateOnly(2026, 9, 12), 12.5m, true) };

        var arabic = CsvExportWriter.Write(rows, map, ExportLanguage.Arabic);
        Assert.Equal("الرقم,النوع,تاريخ الاستلام,الكمية,نشط", arabic.Split('\n')[0].TrimEnd('\r'));
        Assert.Equal("\"A, \"\"quoted\"\"\",استلام,12/09/2026,12.5,نعم", arabic.Split('\n')[1].TrimEnd('\r'));

        var english = CsvExportWriter.Write(rows, map, ExportLanguage.English);
        Assert.Equal("Number,Type,Received at,Quantity,Active", english.Split('\n')[0].TrimEnd('\r'));
        Assert.Equal("\"A, \"\"quoted\"\"\",Receipt,2026-09-12,12.5,Yes", english.Split('\n')[1].TrimEnd('\r'));

        Assert.Equal(ExportLanguage.Arabic, ExportLanguage.FromAcceptLanguage("ar-SA,ar;q=0.9,en;q=0.8"));
        Assert.Equal(ExportLanguage.English, ExportLanguage.FromAcceptLanguage("en-GB"));
        Assert.Equal(ExportLanguage.English, ExportLanguage.FromAcceptLanguage(null));
        Assert.Equal([0xEF, 0xBB, 0xBF], CsvExportWriter.Bytes("x").Take(3));
    }

    private enum Kind { Receipt = 1 }

    private sealed record Row(string Number, Kind Type, DateOnly ReceivedAt, decimal Quantity, bool IsActive);
}
