using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Commands.VerifyLaboratoryResult;

public sealed class VerifyLaboratoryResultCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<VerifyLaboratoryResultCommand, Result>
{
    public async Task<Result> Handle(VerifyLaboratoryResultCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<LaboratoryResult>();
        var result = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (result is null)
            return Result.Failure(Error.NotFound("LaboratoryResult.NotFound", $"Laboratory result '{request.Id}' was not found."));

        try
        {
            result.Verify(currentUser.UserId.Value, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("LaboratoryResult.InvalidStatus", ex.Message));
        }

        repository.Update(result);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
