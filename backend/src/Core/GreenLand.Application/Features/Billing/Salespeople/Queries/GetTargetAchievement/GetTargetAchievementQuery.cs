using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Salespeople.DTOs;

namespace GreenLand.Application.Features.Billing.Salespeople.Queries.GetTargetAchievement;

/// <summary>Target Achievement (spec §19) -- compares a salesperson's <see cref="Domain.Entities.Billing.SalesTarget"/>
/// for one fiscal period against that exact same period's Revenue by Salesperson figure
/// <c>GetSalespersonPerformanceQueryHandler</c> already computes (only invoices that actually
/// posted; a Draft isn't revenue, a Voided/Cancelled one never was).</summary>
public sealed record GetTargetAchievementQuery(Guid SalespersonId, Guid FiscalPeriodId) : IQuery<Result<TargetAchievementDto>>, IRequirePermission
{
    public string PermissionCode => "billing:salespeople:read";
}
