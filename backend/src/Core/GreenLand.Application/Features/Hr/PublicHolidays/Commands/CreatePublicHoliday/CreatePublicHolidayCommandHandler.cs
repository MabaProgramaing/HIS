using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PublicHolidays.Commands.CreatePublicHoliday;

public sealed class CreatePublicHolidayCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreatePublicHolidayCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePublicHolidayCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is not null)
        {
            var facilityExists = await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId.Value, cancellationToken) is not null;

            if (!facilityExists)
                return Result.Failure<Guid>(Error.Validation("PublicHoliday.InvalidFacility", "The specified facility does not exist."));
        }

        var repository = unitOfWork.Repository<PublicHoliday>();

        var holiday = PublicHoliday.Create(request.FacilityId, request.HolidayDate, request.Name, request.Type);

        await repository.AddAsync(holiday, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(holiday.Id);
    }
}
