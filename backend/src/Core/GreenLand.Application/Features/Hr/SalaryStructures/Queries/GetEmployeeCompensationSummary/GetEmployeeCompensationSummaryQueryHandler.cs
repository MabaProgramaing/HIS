using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SalaryStructures.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Queries.GetEmployeeCompensationSummary;

/// <summary>Computes Compa-Ratio (current salary / band midpoint, spec §59-60) at read time -- there is no
/// persisted Compa-Ratio column anywhere in this build. The matched <see cref="SalaryBand"/> prefers a
/// facility-specific band over an organization-wide one for the same <see cref="JobGrade"/>, the same
/// "most specific wins" convention <see cref="LeavePolicy"/>/<see cref="OnboardingTemplate"/> already
/// established.</summary>
public sealed class GetEmployeeCompensationSummaryQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEmployeeCompensationSummaryQuery, Result<EmployeeCompensationSummaryDto>>
{
    public async Task<Result<EmployeeCompensationSummaryDto>> Handle(GetEmployeeCompensationSummaryQuery request, CancellationToken cancellationToken)
    {
        var employee = await dbContext.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<EmployeeCompensationSummaryDto>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var activeContract = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == request.EmployeeId && c.Status == ContractStatus.Active)
            .OrderByDescending(c => c.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        var currentSalary = activeContract?.BaseSalary ?? 0m;

        var position = await dbContext.Positions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == employee.CurrentPositionId, cancellationToken);

        SalaryBand? band = null;

        if (position?.JobGradeId is not null)
        {
            var candidateBands = await dbContext.SalaryBands.AsNoTracking()
                .Where(b => b.JobGradeId == position.JobGradeId.Value && b.IsActive
                    && (b.FacilityId == null || b.FacilityId == position.FacilityId))
                .ToListAsync(cancellationToken);

            band = candidateBands.OrderByDescending(b => b.FacilityId != null).FirstOrDefault();
        }

        decimal? compaRatio = band is not null && band.MidSalary > 0 ? Math.Round(currentSalary / band.MidSalary, 4) : null;

        int? currentStepNumber = null;
        Guid? nextStepId = null;
        int? nextStepNumber = null;

        if (activeContract?.SalaryStepId is not null)
        {
            var currentStep = await dbContext.SalarySteps.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == activeContract.SalaryStepId.Value, cancellationToken);

            if (currentStep is not null)
            {
                currentStepNumber = currentStep.StepNumber;

                var nextStep = await dbContext.SalarySteps.AsNoTracking()
                    .Where(s => s.SalaryBandId == currentStep.SalaryBandId && s.StepNumber == currentStep.StepNumber + 1 && s.IsActive)
                    .FirstOrDefaultAsync(cancellationToken);

                nextStepId = nextStep?.Id;
                nextStepNumber = nextStep?.StepNumber;
            }
        }

        var dto = new EmployeeCompensationSummaryDto(
            employee.Id,
            $"{employee.Name.FirstName} {employee.Name.LastName}",
            currentSalary,
            band?.Id,
            band?.MinSalary,
            band?.MidSalary,
            band?.MaxSalary,
            compaRatio,
            activeContract?.SalaryStepId,
            currentStepNumber,
            nextStepId,
            nextStepNumber);

        return Result.Success(dto);
    }
}
