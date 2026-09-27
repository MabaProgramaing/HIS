using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Salespeople.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Queries.GetTargetAchievement;

public sealed class GetTargetAchievementQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetTargetAchievementQuery, Result<TargetAchievementDto>>
{
    private static readonly SalesInvoiceStatus[] RevenueStatuses =
        [SalesInvoiceStatus.Posted, SalesInvoiceStatus.PartiallyPaid, SalesInvoiceStatus.Paid];

    public async Task<Result<TargetAchievementDto>> Handle(GetTargetAchievementQuery request, CancellationToken cancellationToken)
    {
        var salesperson = await dbContext.Salespeople.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SalespersonId, cancellationToken);

        if (salesperson is null)
            return Result.Failure<TargetAchievementDto>(Error.NotFound("TargetAchievement.SalespersonNotFound", $"Salesperson '{request.SalespersonId}' was not found."));

        var target = await dbContext.SalesTargets.AsNoTracking()
            .FirstOrDefaultAsync(t => t.SalespersonId == request.SalespersonId && t.FiscalPeriodId == request.FiscalPeriodId, cancellationToken);

        if (target is null)
            return Result.Failure<TargetAchievementDto>(Error.NotFound(
                "TargetAchievement.NoTarget", $"No sales target has been set for '{salesperson.Code}' in this fiscal period."));

        var revenue = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => i.SalespersonId == request.SalespersonId && i.FiscalPeriodId == request.FiscalPeriodId && RevenueStatuses.Contains(i.Status))
            .Select(i => i.BaseAmount)
            .SumAsync(cancellationToken);

        var variance = revenue - target.TargetAmount;
        var achievementPercentage = Math.Round(revenue / target.TargetAmount * 100m, 2);

        return Result.Success(new TargetAchievementDto(
            salesperson.Id, salesperson.Code, salesperson.Name, request.FiscalPeriodId, target.TargetAmount, revenue, variance, achievementPercentage));
    }
}
