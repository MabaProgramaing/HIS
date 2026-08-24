using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Privileges.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Privileges.Queries.ListClinicalPrivileges;

public sealed class ListClinicalPrivilegesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListClinicalPrivilegesQuery, Result<IReadOnlyList<ClinicalPrivilegeDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicalPrivilegeDto>>> Handle(ListClinicalPrivilegesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ClinicalPrivileges.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(p => p.IsActive);

        var privileges = await query
            .OrderBy(p => p.Name)
            .Select(p => new ClinicalPrivilegeDto(
                p.Id, p.Code, p.Name, p.Description, p.Specialty, p.RequiredCredentialCategory == null ? null : p.RequiredCredentialCategory.ToString(), p.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ClinicalPrivilegeDto>>(privileges);
    }
}
