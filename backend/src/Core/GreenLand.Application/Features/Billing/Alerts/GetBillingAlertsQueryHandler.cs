using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Billing.Alerts;

public sealed class GetBillingAlertsQueryHandler(
    BillingAlertsBuilder builder, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetBillingAlertsQuery, Result<BillingAlertsDto>>
{
    public async Task<Result<BillingAlertsDto>> Handle(GetBillingAlertsQuery request, CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;
        var alerts = await builder.BuildAsync(currentUser.HasPermission, now, cancellationToken);

        return Result.Success(new BillingAlertsDto(now, alerts.Sum(a => a.Count), alerts));
    }
}
