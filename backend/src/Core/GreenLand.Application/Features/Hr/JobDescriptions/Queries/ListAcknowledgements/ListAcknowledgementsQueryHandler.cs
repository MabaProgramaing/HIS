using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobDescriptions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Queries.ListAcknowledgements;

public sealed class ListAcknowledgementsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAcknowledgementsQuery, Result<List<JobDescriptionAcknowledgementDto>>>
{
    public async Task<Result<List<JobDescriptionAcknowledgementDto>>> Handle(ListAcknowledgementsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from a in dbContext.JobDescriptionAcknowledgements.AsNoTracking()
            where a.JobDescriptionId == request.JobDescriptionId
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            orderby a.AcknowledgedAt descending
            select new JobDescriptionAcknowledgementDto(
                a.Id, a.JobDescriptionId, a.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, a.SignedBy, a.AcknowledgedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
