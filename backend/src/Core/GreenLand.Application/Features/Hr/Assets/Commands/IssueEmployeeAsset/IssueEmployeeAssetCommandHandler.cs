using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Assets.Commands.IssueEmployeeAsset;

public sealed class IssueEmployeeAssetCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<IssueEmployeeAssetCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(IssueEmployeeAssetCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.Validation("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var asset = EmployeeAsset.Create(
            request.EmployeeId, request.AssetType, request.IssueDate, request.Condition,
            request.AssetName, request.SerialNumber, request.ReturnDueDate, request.Notes);

        await unitOfWork.Repository<EmployeeAsset>().AddAsync(asset, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(asset.Id);
    }
}
