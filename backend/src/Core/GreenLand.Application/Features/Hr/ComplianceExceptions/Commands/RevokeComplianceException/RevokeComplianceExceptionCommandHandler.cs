using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ComplianceExceptions.Commands.RevokeComplianceException;

public sealed class RevokeComplianceExceptionCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RevokeComplianceExceptionCommand, Result>
{
    public async Task<Result> Handle(RevokeComplianceExceptionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ComplianceException>();
        var exception = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (exception is null)
            return Result.Failure(Error.NotFound("ComplianceException.NotFound", $"Compliance exception '{request.Id}' was not found."));

        if (exception.Status != ComplianceExceptionStatus.Active)
            return Result.Failure(Error.Conflict("ComplianceException.NotActive", "Only an active compliance exception can be revoked."));

        exception.Revoke(request.Reason, dateTimeProvider.UtcNow);
        repository.Update(exception);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
