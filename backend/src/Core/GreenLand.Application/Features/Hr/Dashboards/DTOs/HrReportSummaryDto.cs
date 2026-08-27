namespace GreenLand.Application.Features.Hr.Dashboards.DTOs;

/// <summary>An AI-generated narrative summary (spec §160 "HR Report Summaries") over an existing dashboard's
/// already-computed figures. Wrapped in a record (rather than returning a bare string) so the API always
/// serializes it as JSON -- ASP.NET Core's default output formatter renders a bare `string` action result as
/// `text/plain`, which every other endpoint in this API does not do and which the Angular `ApiClient` does not
/// expect.</summary>
public sealed record HrReportSummaryDto(string Summary);
