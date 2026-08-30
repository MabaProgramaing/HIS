using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;
using GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Queries.ListReviews;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Performance;

public sealed record EssListMyPerformanceReviewsQuery(Guid? CycleId = null, PerformanceReviewStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<PerformanceReviewDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyPerformanceReviewsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyPerformanceReviewsQuery, Result<PagedResult<PerformanceReviewDto>>>
{
    public async Task<Result<PagedResult<PerformanceReviewDto>>> Handle(EssListMyPerformanceReviewsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<PerformanceReviewDto>>(employeeResult.FirstError);

        var query = new ListReviewsQuery(
            employeeResult.Value.Id, request.CycleId, request.Status, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        var result = await new ListReviewsQueryHandler(dbContext).Handle(query, cancellationToken);

        if (result.IsFailure)
            return result;

        var masked = result.Value.Items.Select(r => r.WithDraftDetailsMaskedForEmployee()).ToList();

        return Result.Success(new PagedResult<PerformanceReviewDto>(masked, result.Value.TotalCount, result.Value.PageNumber, result.Value.PageSize));
    }
}
