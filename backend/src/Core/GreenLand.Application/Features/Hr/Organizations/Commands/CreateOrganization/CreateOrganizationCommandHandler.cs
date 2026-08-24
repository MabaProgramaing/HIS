using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Organizations.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Organizations.Commands.CreateOrganization;

public sealed class CreateOrganizationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateOrganizationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOrganizationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Organization>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new OrganizationByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Organization.CodeTaken", $"Organization code '{code}' is already in use."));

        var organization = Organization.Create(request.Code, request.Name, request.ArabicName, request.LegalName, request.Country);

        await repository.AddAsync(organization, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(organization.Id);
    }
}
