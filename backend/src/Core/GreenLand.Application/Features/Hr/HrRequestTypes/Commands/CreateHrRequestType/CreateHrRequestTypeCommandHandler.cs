using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.HrRequestTypes.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.HrRequestTypes.Commands.CreateHrRequestType;

public sealed class CreateHrRequestTypeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateHrRequestTypeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateHrRequestTypeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<HrRequestType>();

        var code = request.Code.Trim().ToUpperInvariant();
        var existing = await repository.FirstOrDefaultAsync(new HrRequestTypeByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("HrRequestType.CodeTaken", $"Request type code '{code}' is already in use."));

        var requestType = HrRequestType.Create(request.Code, request.Name, request.AllowedInitiator, request.RequiresAttachment, request.ArabicName, request.Description);

        await repository.AddAsync(requestType, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(requestType.Id);
    }
}
