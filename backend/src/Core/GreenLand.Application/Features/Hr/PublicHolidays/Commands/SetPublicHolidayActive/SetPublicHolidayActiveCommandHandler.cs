using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PublicHolidays.Commands.SetPublicHolidayActive;

public sealed class SetPublicHolidayActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetPublicHolidayActiveCommand, Result>
{
    public async Task<Result> Handle(SetPublicHolidayActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PublicHoliday>();

        var holiday = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (holiday is null)
            return Result.Failure(Error.NotFound("PublicHoliday.NotFound", $"Public holiday '{request.Id}' was not found."));

        if (request.IsActive)
            holiday.Activate();
        else
            holiday.Deactivate();

        repository.Update(holiday);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
