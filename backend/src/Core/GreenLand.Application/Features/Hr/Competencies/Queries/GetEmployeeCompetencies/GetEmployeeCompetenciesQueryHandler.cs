using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Competencies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Competencies.Queries.GetEmployeeCompetencies;

public sealed class GetEmployeeCompetenciesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEmployeeCompetenciesQuery, Result<List<EmployeeCompetencyDto>>>
{
    public async Task<Result<List<EmployeeCompetencyDto>>> Handle(GetEmployeeCompetenciesQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from ec in dbContext.EmployeeCompetencies.AsNoTracking()
            where ec.EmployeeId == request.EmployeeId
            join c in dbContext.Competencies.AsNoTracking() on ec.CompetencyId equals c.Id
            orderby c.Name
            select new EmployeeCompetencyDto(
                ec.Id, ec.EmployeeId, ec.CompetencyId, c.Name, c.Type.ToString(), ec.Status.ToString(),
                ec.AchievedLevel == null ? null : ec.AchievedLevel.ToString(), ec.LastAssessedAt, ec.ExpiryDate, ec.ReassessmentDate))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
