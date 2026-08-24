using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Organizations.Commands.SetOrganizationActive;

public sealed class SetOrganizationActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetOrganizationActiveCommand, Result>
{
    public async Task<Result> Handle(SetOrganizationActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Organization>();

        var organization = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (organization is null)
            return Result.Failure(Error.NotFound("Organization.NotFound", $"Organization '{request.Id}' was not found."));

        if (request.IsActive)
            organization.Activate();
        else
            organization.Deactivate();

        repository.Update(organization);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
