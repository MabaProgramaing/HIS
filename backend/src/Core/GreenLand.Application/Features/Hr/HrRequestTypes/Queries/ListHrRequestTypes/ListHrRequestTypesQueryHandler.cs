using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.HrRequestTypes.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.HrRequestTypes.Queries.ListHrRequestTypes;

public sealed class ListHrRequestTypesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListHrRequestTypesQuery, Result<IReadOnlyList<HrRequestTypeDto>>>
{
    public async Task<Result<IReadOnlyList<HrRequestTypeDto>>> Handle(ListHrRequestTypesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.HrRequestTypes.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(t => t.IsActive);

        var requestTypes = await query
            .OrderBy(t => t.Name)
            .Select(t => new HrRequestTypeDto(t.Id, t.Code, t.Name, t.ArabicName, t.AllowedInitiator.ToString(), t.RequiresAttachment, t.Description, t.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<HrRequestTypeDto>>(requestTypes);
    }
}
