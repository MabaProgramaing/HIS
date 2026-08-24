using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Organizations.Commands.UpdateOrganization;

public sealed class UpdateOrganizationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateOrganizationCommand, Result>
{
    public async Task<Result> Handle(UpdateOrganizationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Organization>();

        var organization = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (organization is null)
            return Result.Failure(Error.NotFound("Organization.NotFound", $"Organization '{request.Id}' was not found."));

        organization.Update(request.Name, request.ArabicName, request.LegalName, request.Country);

        repository.Update(organization);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
