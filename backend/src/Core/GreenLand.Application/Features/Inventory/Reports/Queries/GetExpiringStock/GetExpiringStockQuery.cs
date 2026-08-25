using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Reports.DTOs;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetExpiringStock;

public sealed record GetExpiringStockQuery(Guid? WarehouseId, string? Search = null, int WithinDays = 90)
    : IQuery<Result<ExpiringStockReportDto>>;
