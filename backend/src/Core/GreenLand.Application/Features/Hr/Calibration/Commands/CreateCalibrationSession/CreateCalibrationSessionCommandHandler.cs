using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Calibration.Commands.CreateCalibrationSession;

public sealed class CreateCalibrationSessionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateCalibrationSessionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCalibrationSessionCommand request, CancellationToken cancellationToken)
    {
        var cycleExists = await dbContext.PerformanceReviewCycles.AsNoTracking().AnyAsync(c => c.Id == request.CycleId, cancellationToken);

        if (!cycleExists)
            return Result.Failure<Guid>(Error.Validation("CalibrationSession.InvalidCycle", "The specified performance review cycle does not exist."));

        var calibratorExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.CalibratorId, cancellationToken);

        if (!calibratorExists)
            return Result.Failure<Guid>(Error.Validation("CalibrationSession.InvalidCalibrator", "The specified calibrator does not exist."));

        var session = CalibrationSession.Create(
            request.CycleId, request.Name, request.CalibratorId, dateTimeProvider.UtcNow, request.OrgUnitId, request.FacilityId);

        await unitOfWork.Repository<CalibrationSession>().AddAsync(session, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(session.Id);
    }
}
