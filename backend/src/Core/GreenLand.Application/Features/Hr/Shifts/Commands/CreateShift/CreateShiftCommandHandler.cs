using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Shifts.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Shifts.Commands.CreateShift;

public sealed class CreateShiftCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateShiftCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateShiftCommand request, CancellationToken cancellationToken)
    {
        var facilityExists = await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId, cancellationToken) is not null;

        if (!facilityExists)
            return Result.Failure<Guid>(Error.Validation("Shift.InvalidFacility", "The specified facility does not exist."));

        var repository = unitOfWork.Repository<Shift>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new ShiftByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Shift.CodeTaken", $"Shift code '{code}' is already in use."));

        var shift = Shift.Create(
            request.FacilityId,
            request.Code,
            request.Name,
            request.Type,
            request.StartTime,
            request.EndTime,
            request.CrossesMidnight,
            request.BreakMinutes,
            request.GracePeriodMinutes,
            request.MinimumHours,
            request.MaximumHours,
            request.NightWindowStart,
            request.NightWindowEnd,
            request.WeekendDay1,
            request.WeekendDay2);

        await repository.AddAsync(shift, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(shift.Id);
    }
}
