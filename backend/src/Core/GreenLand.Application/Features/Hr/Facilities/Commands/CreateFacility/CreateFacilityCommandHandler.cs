using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Facilities.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Facilities.Commands.CreateFacility;

public sealed class CreateFacilityCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateFacilityCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateFacilityCommand request, CancellationToken cancellationToken)
    {
        var organizationExists = await dbContext.Organizations.AsNoTracking()
            .AnyAsync(o => o.Id == request.OrganizationId, cancellationToken);

        if (!organizationExists)
            return Result.Failure<Guid>(Error.Validation("Facility.InvalidOrganization", "The specified organization does not exist."));

        var repository = unitOfWork.Repository<Facility>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new FacilityByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Facility.CodeTaken", $"Facility code '{code}' is already in use."));

        var facility = Facility.Create(
            request.OrganizationId,
            request.Code,
            request.Name,
            request.Type,
            request.ArabicName,
            request.Country,
            request.City,
            request.Address,
            request.TimeZone,
            request.Currency);

        await repository.AddAsync(facility, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(facility.Id);
    }
}
