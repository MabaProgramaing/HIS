using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Commands.CorrectLaboratoryResult;

public sealed class CorrectLaboratoryResultCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CorrectLaboratoryResultCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CorrectLaboratoryResultCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<LaboratoryResult>();
        var original = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (original is null)
            return Result.Failure<Guid>(Error.NotFound("LaboratoryResult.NotFound", $"Laboratory result '{request.Id}' was not found."));

        LaboratoryResult correction;

        try
        {
            correction = original.CreateCorrection(
                request.NumericResult, request.TextResult, request.AbnormalFlag, request.CriticalFlag,
                request.Interpretation, request.Comments, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("LaboratoryResult.InvalidStatus", ex.Message));
        }

        await repository.AddAsync(correction, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(correction.Id);
    }
}
