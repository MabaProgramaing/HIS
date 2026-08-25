using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Queries.GetCareerDevelopmentGapAnalysis;

public sealed class GetCareerDevelopmentGapAnalysisQueryHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<GetCareerDevelopmentGapAnalysisQuery, Result<CareerDevelopmentGapAnalysisDto>>
{
    public async Task<Result<CareerDevelopmentGapAnalysisDto>> Handle(
        GetCareerDevelopmentGapAnalysisQuery request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<CareerDevelopmentGapAnalysisDto>(
                Error.Validation("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (await unitOfWork.Repository<Position>().GetByIdAsync(request.TargetPositionId, cancellationToken) is null)
            return Result.Failure<CareerDevelopmentGapAnalysisDto>(
                Error.Validation("Position.NotFound", $"Position '{request.TargetPositionId}' was not found."));

        var requiredCompetencies = await (
            from pc in dbContext.PositionCompetencies.AsNoTracking()
            where pc.PositionId == request.TargetPositionId
            join c in dbContext.Competencies.AsNoTracking() on pc.CompetencyId equals c.Id
            orderby c.Name
            select new { pc.CompetencyId, c.Name, pc.IsMandatory })
            .ToListAsync(cancellationToken);

        var employeeCompetencies = await dbContext.EmployeeCompetencies.AsNoTracking()
            .Where(ec => ec.EmployeeId == request.EmployeeId)
            .ToDictionaryAsync(ec => ec.CompetencyId, ec => ec.Status, cancellationToken);

        var competencies = requiredCompetencies
            .Select(rc =>
            {
                var isAssessed = employeeCompetencies.TryGetValue(rc.CompetencyId, out var status);
                var employeeStatus = isAssessed ? status.ToString() : "NotAssessed";
                var isGap = rc.IsMandatory && (!isAssessed || status != CompetencyAssessmentResult.Competent);

                return new CompetencyGapDto(rc.CompetencyId, rc.Name, rc.IsMandatory, employeeStatus, isGap);
            })
            .ToList();

        var dto = new CareerDevelopmentGapAnalysisDto(request.EmployeeId, request.TargetPositionId, competencies);

        return Result.Success(dto);
    }
}
