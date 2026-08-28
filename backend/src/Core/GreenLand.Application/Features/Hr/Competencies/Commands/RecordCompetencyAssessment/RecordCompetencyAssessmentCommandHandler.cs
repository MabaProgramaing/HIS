using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Competencies.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Competencies.Commands.RecordCompetencyAssessment;

/// <summary>Records one assessment event and folds the result into the employee's EmployeeCompetency current-state row (spec §31), creating that row on first assessment -- the same "append-only history + current-state projection" shape used by EmploymentAssignment.</summary>
public sealed class RecordCompetencyAssessmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordCompetencyAssessmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordCompetencyAssessmentCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("CompetencyAssessment.InvalidEmployee", "The specified employee does not exist."));

        var competencyExists = await dbContext.Competencies.AsNoTracking().AnyAsync(c => c.Id == request.CompetencyId, cancellationToken);

        if (!competencyExists)
            return Result.Failure<Guid>(Error.Validation("CompetencyAssessment.InvalidCompetency", "The specified competency does not exist."));

        var assessorExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.AssessorId, cancellationToken);

        if (!assessorExists)
            return Result.Failure<Guid>(Error.Validation("CompetencyAssessment.InvalidAssessor", "The specified assessor does not exist."));

        var assessment = CompetencyAssessment.Create(
            request.EmployeeId, request.CompetencyId, request.AssessorId, request.AssessmentDate, request.AssessmentMethod,
            request.Score, request.Result, request.Level, request.Evidence, request.ExpiryDate, request.ReassessmentDate);

        await unitOfWork.Repository<CompetencyAssessment>().AddAsync(assessment, cancellationToken);

        var employeeCompetencyRepository = unitOfWork.Repository<EmployeeCompetency>();

        var employeeCompetency = await employeeCompetencyRepository.FirstOrDefaultAsync(
            new EmployeeCompetencyByEmployeeAndCompetencySpec(request.EmployeeId, request.CompetencyId), cancellationToken);

        if (employeeCompetency is null)
        {
            employeeCompetency = EmployeeCompetency.Create(request.EmployeeId, request.CompetencyId);
            employeeCompetency.ApplyAssessment(request.Result, request.Level, dateTimeProvider.UtcNow, request.ExpiryDate, request.ReassessmentDate);
            await employeeCompetencyRepository.AddAsync(employeeCompetency, cancellationToken);
        }
        else
        {
            employeeCompetency.ApplyAssessment(request.Result, request.Level, dateTimeProvider.UtcNow, request.ExpiryDate, request.ReassessmentDate);
            employeeCompetencyRepository.Update(employeeCompetency);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(assessment.Id);
    }
}
