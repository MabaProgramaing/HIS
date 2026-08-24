using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PublicHolidays.Commands.UpdatePublicHoliday;

public sealed class UpdatePublicHolidayCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdatePublicHolidayCommand, Result>
{
    public async Task<Result> Handle(UpdatePublicHolidayCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PublicHoliday>();

        var holiday = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (holiday is null)
            return Result.Failure(Error.NotFound("PublicHoliday.NotFound", $"Public holiday '{request.Id}' was not found."));

        holiday.Update(request.HolidayDate, request.Name, request.Type);

        repository.Update(holiday);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
