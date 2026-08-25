using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Calibration.Commands.CloseCalibrationSession;

public sealed class CloseCalibrationSessionCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CloseCalibrationSessionCommand, Result>
{
    public async Task<Result> Handle(CloseCalibrationSessionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CalibrationSession>();
        var session = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (session is null)
            return Result.Failure(Error.NotFound("CalibrationSession.NotFound", $"Calibration session '{request.Id}' was not found."));

        if (session.Status != CalibrationSessionStatus.Open)
            return Result.Failure(Error.Conflict("CalibrationSession.NotOpen", "Only an open calibration session can be closed."));

        session.Close(dateTimeProvider.UtcNow);
        repository.Update(session);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
