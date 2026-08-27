using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.Commands.AcknowledgeClinicalAlert;

public sealed class AcknowledgeClinicalAlertCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AcknowledgeClinicalAlertCommand, Result>
{
    public async Task<Result> Handle(AcknowledgeClinicalAlertCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<ClinicalAlert>();
        var alert = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (alert is null)
            return Result.Failure(Error.NotFound("ClinicalAlert.NotFound", $"Clinical alert '{request.Id}' was not found."));

        try
        {
            alert.Acknowledge(currentUser.UserId.Value, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("ClinicalAlert.InvalidStatus", ex.Message));
        }

        repository.Update(alert);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
