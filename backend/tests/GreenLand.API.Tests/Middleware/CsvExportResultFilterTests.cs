using System.Text;
using GreenLand.API.Middleware;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Export;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace GreenLand.API.Tests.Middleware;

/// <summary>
/// The file the export produces: one column per scalar DTO property with a readable header, RFC 4180
/// quoting where a value needs it, a BOM so Excel reads Arabic as Arabic, one audit event -- and no
/// file at all unless the request asked for one on an inventory path.
/// </summary>
public class CsvExportResultFilterTests
{
    private sealed record RowDto(Guid Id, string Number, string? SupplierArabicName, decimal Quantity, DateOnly DueDate, IReadOnlyList<string> Lines);

    private enum MappedStatus { Draft = 1, Approved = 2 }

    private sealed record MappedRowDto(string Number, MappedStatus Status, DateOnly ReceivedAt, bool IsActive);

    private sealed class RecordingAudit : IAuditService
    {
        public List<(string EventType, string? Metadata)> Events { get; } = [];

        public Task RecordAsync(string eventType, string result, Guid? actorUserId = null, string? actorUsername = null, Guid? subjectUserId = null,
            string? ipAddress = null, string? metadata = null, Guid? patientId = null, string? entityType = null, Guid? entityId = null,
            string? facility = null, Guid? sessionId = null, CancellationToken cancellationToken = default)
        {
            Events.Add((eventType, metadata));
            return Task.CompletedTask;
        }
    }

    private sealed class Nobody : ICurrentUserService
    {
        public Guid? UserId => Guid.NewGuid();
        public Guid? SessionId => null;
        public string? IpAddress => null;
        public string? Username => "alice";
        public bool IsAuthenticated => true;
        public bool HasPermission(string permissionCode) => true;
        public IReadOnlyCollection<string> Permissions => [];
    }

    private static (ResultExecutingContext Context, RecordingAudit Audit) Arrange(string path, string queryString, object value, string? acceptLanguage = null)
    {
        var http = new DefaultHttpContext();
        http.Request.Path = path;
        http.Request.QueryString = new QueryString(queryString);
        if (acceptLanguage is not null)
            http.Request.Headers.AcceptLanguage = acceptLanguage;

        var action = new ActionContext(http, new RouteData(), new ActionDescriptor());
        var context = new ResultExecutingContext(action, [], new ObjectResult(value), controller: new object());

        return (context, new RecordingAudit());
    }

    private static async Task<IActionResult> Run(ResultExecutingContext context, RecordingAudit audit, IExportColumnMap? map = null)
    {
        var filter = new CsvExportResultFilter(audit, new Nobody(), new ExportColumnMapRegistry(map is null ? [] : [map]));
        await filter.OnResultExecutionAsync(context, () => Task.FromResult(new ResultExecutedContext(context, [], context.Result, new object())));
        return context.Result;
    }

    [Fact]
    public async Task ACursorPage_BecomesAFile_WithReadableHeadersAndQuotedValues()
    {
        var rows = new List<RowDto>
        {
            new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "PO-1", "مورد, أول", 12.5m, new DateOnly(2026, 9, 12), ["x"]),
            new(Guid.Parse("22222222-2222-2222-2222-222222222222"), "PO-\"2\"", null, 3m, new DateOnly(2026, 9, 13), []),
        };
        var (context, audit) = Arrange("/api/v1/inventory/purchase-orders", "?status=Draft&format=csv", new CursorPagedResult<RowDto>(rows, null, 2));

        var result = await Run(context, audit);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal("text/csv; charset=utf-8", file.ContentType);
        Assert.StartsWith("purchase-orders-", file.FileDownloadName);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, file.FileContents.Take(3));

        var lines = Encoding.UTF8.GetString(file.FileContents.Skip(3).ToArray()).TrimEnd().Split(Environment.NewLine);
        // The list property is not a column; the rest read as words.
        Assert.Equal("Id,Number,Supplier Arabic Name,Quantity,Due Date", lines[0]);
        Assert.Equal("11111111-1111-1111-1111-111111111111,PO-1,\"مورد, أول\",12.5,2026-09-12", lines[1]);
        Assert.Equal("22222222-2222-2222-2222-222222222222,\"PO-\"\"2\"\"\",,3,2026-09-13", lines[2]);

        var (eventType, metadata) = Assert.Single(audit.Events);
        Assert.Equal(AuditEventTypes.InventoryExport, eventType);
        Assert.Contains("\"rows\":2", metadata);
        Assert.Contains("status=Draft", metadata);
    }

    [Fact]
    public async Task AMappedRow_IsWrittenInTheReadersLanguage_WithLocalisedEnumsAndDates()
    {
        var rows = new List<MappedRowDto> { new("PO-7", MappedStatus.Approved, new DateOnly(2026, 9, 12), true) };
        var map = ExportColumnMap<MappedRowDto>.Reflect();

        var (arabic, audit) = Arrange("/api/v1/inventory/purchase-orders", "?format=csv", rows, acceptLanguage: "ar-SA,ar;q=0.9");
        var file = Assert.IsType<FileContentResult>(await Run(arabic, audit, map));
        var text = Encoding.UTF8.GetString(file.FileContents);
        Assert.StartsWith("﻿", text);
        Assert.Contains("الرقم,الحالة,تاريخ الاستلام,نشط", text);
        Assert.Contains("PO-7,معتمد,12/09/2026,نعم", text);

        var (english, audit2) = Arrange("/api/v1/inventory/purchase-orders", "?format=csv", rows, acceptLanguage: "en-GB");
        var text2 = Encoding.UTF8.GetString(Assert.IsType<FileContentResult>(await Run(english, audit2, map)).FileContents);
        Assert.Contains("Number,Status,Received at,Active", text2);
        Assert.Contains("PO-7,Approved,2026-09-12,Yes", text2);
    }

    [Fact]
    public async Task APharmacyList_IsExportedToo()
    {
        var (context, audit) = Arrange("/api/v1/pharmacy/orders", "?format=csv", new List<RowDto> { new(Guid.NewGuid(), "RX-1", null, 1m, new DateOnly(2026, 9, 12), []) });

        var file = Assert.IsType<FileContentResult>(await Run(context, audit));
        Assert.StartsWith("orders-", file.FileDownloadName);
    }

    [Fact]
    public async Task APlainList_IsExportedToo()
    {
        var (context, audit) = Arrange("/api/v1/inventory/asns", "?format=csv", new List<RowDto> { new(Guid.NewGuid(), "ASN-1", null, 1m, new DateOnly(2026, 1, 1), []) });

        Assert.IsType<FileContentResult>(await Run(context, audit));
    }

    [Fact]
    public async Task WithoutFormatCsv_TheJsonAnswerIsUntouched()
    {
        var (context, audit) = Arrange("/api/v1/inventory/asns", "?status=Announced", new List<RowDto>());

        Assert.IsType<ObjectResult>(await Run(context, audit));
        Assert.Empty(audit.Events);
    }

    [Fact]
    public async Task OutsideInventory_TheFilterStaysOut()
    {
        var (context, audit) = Arrange("/api/v1/hr/employees", "?format=csv", new List<RowDto>());

        Assert.IsType<ObjectResult>(await Run(context, audit));
        Assert.Empty(audit.Events);
    }

    [Fact]
    public async Task AnErrorResponse_IsNotDressedAsAFile()
    {
        var (context, audit) = Arrange("/api/v1/inventory/asns", "?format=csv", new ProblemDetails { Status = 413 });
        ((ObjectResult)context.Result).StatusCode = 413;

        Assert.IsType<ObjectResult>(await Run(context, audit));
        Assert.Empty(audit.Events);
    }
}
