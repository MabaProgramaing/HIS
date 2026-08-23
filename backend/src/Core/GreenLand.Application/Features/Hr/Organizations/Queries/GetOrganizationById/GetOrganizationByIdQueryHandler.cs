using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Organizations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Organizations.Queries.GetOrganizationById;

public sealed class GetOrganizationByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOrganizationByIdQuery, Result<OrganizationDto>>
{
    public async Task<Result<OrganizationDto>> Handle(GetOrganizationByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.Organizations
            .AsNoTracking()
            .Where(o => o.Id == request.Id)
            .Select(o => new OrganizationDto(o.Id, o.Code, o.Name, o.ArabicName, o.LegalName, o.Country, o.IsActive, o.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<OrganizationDto>(Error.NotFound("Organization.NotFound", $"Organization '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
