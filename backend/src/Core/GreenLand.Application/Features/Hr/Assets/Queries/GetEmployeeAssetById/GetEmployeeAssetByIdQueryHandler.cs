using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Assets.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Assets.Queries.GetEmployeeAssetById;

public sealed class GetEmployeeAssetByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEmployeeAssetByIdQuery, Result<EmployeeAssetDto>>
{
    public async Task<Result<EmployeeAssetDto>> Handle(GetEmployeeAssetByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from a in dbContext.EmployeeAssets.AsNoTracking()
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            where a.Id == request.Id
            select new EmployeeAssetDto(
                a.Id, a.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, e.EmployeeNumber,
                a.AssetType.ToString(), a.AssetName, a.SerialNumber, a.IssueDate, a.Condition.ToString(),
                a.ReturnDueDate, a.Status.ToString(), a.ReturnDate,
                a.ReturnCondition == null ? null : a.ReturnCondition.ToString(), a.Notes, a.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<EmployeeAssetDto>(Error.NotFound("EmployeeAsset.NotFound", $"Asset '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
