using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Facilities.Commands.UpdateFacility;

public sealed class UpdateFacilityCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateFacilityCommand, Result>
{
    public async Task<Result> Handle(UpdateFacilityCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Facility>();

        var facility = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (facility is null)
            return Result.Failure(Error.NotFound("Facility.NotFound", $"Facility '{request.Id}' was not found."));

        facility.Update(request.Name, request.Type, request.ArabicName, request.Country, request.City, request.Address, request.TimeZone, request.Currency);

        repository.Update(facility);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
