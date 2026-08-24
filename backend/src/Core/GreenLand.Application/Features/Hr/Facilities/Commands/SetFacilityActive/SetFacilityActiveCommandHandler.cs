using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Facilities.Commands.SetFacilityActive;

public sealed class SetFacilityActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetFacilityActiveCommand, Result>
{
    public async Task<Result> Handle(SetFacilityActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Facility>();

        var facility = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (facility is null)
            return Result.Failure(Error.NotFound("Facility.NotFound", $"Facility '{request.Id}' was not found."));

        if (request.IsActive)
            facility.Activate();
        else
            facility.Deactivate();

        repository.Update(facility);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
