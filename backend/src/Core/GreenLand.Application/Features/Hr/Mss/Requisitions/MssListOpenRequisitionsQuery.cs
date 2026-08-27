using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Requisitions.DTOs;
using GreenLand.Application.Features.Hr.Requisitions.Queries.ListRequisitions;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Mss.Requisitions;

/// <summary>Requisitions where the caller is the named hiring manager -- reuses <see cref="ListRequisitionsQuery"/>'s own <c>HiringManagerId</c> filter directly, no fresh query needed.</summary>
public sealed record MssListOpenRequisitionsQuery(RequisitionStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<RequisitionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssListOpenRequisitionsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssListOpenRequisitionsQuery, Result<PagedResult<RequisitionDto>>>
{
    public async Task<Result<PagedResult<RequisitionDto>>> Handle(MssListOpenRequisitionsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<RequisitionDto>>(employeeResult.FirstError);

        var query = new ListRequisitionsQuery(
            request.Status, employeeResult.Value.Id, null, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListRequisitionsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
