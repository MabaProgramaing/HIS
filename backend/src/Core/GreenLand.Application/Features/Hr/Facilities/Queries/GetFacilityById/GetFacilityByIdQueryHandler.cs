using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Facilities.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Facilities.Queries.GetFacilityById;

public sealed class GetFacilityByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetFacilityByIdQuery, Result<FacilityDto>>
{
    public async Task<Result<FacilityDto>> Handle(GetFacilityByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await dbContext.Facilities
            .AsNoTracking()
            .Where(f => f.Id == request.Id)
            .Join(dbContext.Organizations.AsNoTracking(), f => f.OrganizationId, o => o.Id, (f, o) => new FacilityDto(
                f.Id,
                f.OrganizationId,
                o.Name,
                f.Code,
                f.Name,
                f.ArabicName,
                f.Type.ToString(),
                f.Country,
                f.City,
                f.Address,
                f.TimeZone,
                f.Currency,
                f.IsActive,
                f.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<FacilityDto>(Error.NotFound("Facility.NotFound", $"Facility '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
