using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Competencies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Competencies.Queries.ListCompetencyAssessments;

public sealed class ListCompetencyAssessmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCompetencyAssessmentsQuery, Result<List<CompetencyAssessmentDto>>>
{
    public async Task<Result<List<CompetencyAssessmentDto>>> Handle(ListCompetencyAssessmentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CompetencyAssessments.AsNoTracking().Where(a => a.EmployeeId == request.EmployeeId);

        if (request.CompetencyId is not null)
            query = query.Where(a => a.CompetencyId == request.CompetencyId);

        var items = await (
            from a in query
            join c in dbContext.Competencies.AsNoTracking() on a.CompetencyId equals c.Id
            join s in dbContext.Employees.AsNoTracking() on a.AssessorId equals s.Id
            orderby a.AssessmentDate descending
            select new CompetencyAssessmentDto(
                a.Id, a.EmployeeId, a.CompetencyId, c.Name, a.AssessorId, s.Name.FirstName + " " + s.Name.LastName,
                a.AssessmentDate, a.AssessmentMethod, a.Score, a.Result.ToString(), a.Level.ToString(), a.Evidence, a.ExpiryDate, a.ReassessmentDate))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
