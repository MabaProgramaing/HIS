using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkAuthorizations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Queries.GetWorkAuthorizationById;

public sealed class GetWorkAuthorizationByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetWorkAuthorizationByIdQuery, Result<WorkAuthorizationDto>>
{
    public async Task<Result<WorkAuthorizationDto>> Handle(GetWorkAuthorizationByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from w in dbContext.WorkAuthorizations.AsNoTracking()
            where w.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on w.EmployeeId equals e.Id
            select new WorkAuthorizationDto(
                w.Id, w.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, e.EmployeeNumber, w.AuthorizationType.ToString(),
                w.DocumentNumber, w.IssuingAuthority, w.SponsorName, w.IssueDate, w.ExpirationDate, w.Status.ToString(),
                w.Notes, w.Version, w.SupersedesWorkAuthorizationId, w.IsCurrentVersion, w.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<WorkAuthorizationDto>(Error.NotFound("WorkAuthorization.NotFound", $"Work authorization '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
