using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Assets.Commands.RecordAssetReturn;

public sealed class RecordAssetReturnCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RecordAssetReturnCommand, Result>
{
    public async Task<Result> Handle(RecordAssetReturnCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmployeeAsset>();

        var asset = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (asset is null)
            return Result.Failure(Error.NotFound("EmployeeAsset.NotFound", $"Asset '{request.Id}' was not found."));

        if (asset.Status != EmployeeAssetStatus.Issued)
            return Result.Failure(Error.Conflict("EmployeeAsset.AlreadyReturned", "This asset has already been recorded as returned."));

        if (request.ReturnDate < asset.IssueDate)
            return Result.Failure(Error.Validation("EmployeeAsset.InvalidReturnDate", "Return date cannot be before the issue date."));

        asset.RecordReturn(request.ReturnDate, request.ReturnCondition, request.Notes);
        repository.Update(asset);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
