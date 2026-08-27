using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Benefits.DTOs;
using GreenLand.Application.Features.Hr.Benefits.Queries.ListBenefitEnrollments;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Benefits;

public sealed record EssListMyBenefitsQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<BenefitEnrollmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyBenefitsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyBenefitsQuery, Result<PagedResult<BenefitEnrollmentDto>>>
{
    public async Task<Result<PagedResult<BenefitEnrollmentDto>>> Handle(EssListMyBenefitsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<BenefitEnrollmentDto>>(employeeResult.FirstError);

        var query = new ListBenefitEnrollmentsQuery(
            employeeResult.Value.Id, null, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListBenefitEnrollmentsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
