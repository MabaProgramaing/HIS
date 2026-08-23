using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.OrgUnits.Commands.SetOrgUnitActive;

public sealed class SetOrgUnitActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetOrgUnitActiveCommand, Result>
{
    public async Task<Result> Handle(SetOrgUnitActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OrgUnit>();

        var orgUnit = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (orgUnit is null)
            return Result.Failure(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.Id}' was not found."));

        if (request.IsActive)
            orgUnit.Activate();
        else
            orgUnit.Deactivate();

        repository.Update(orgUnit);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
