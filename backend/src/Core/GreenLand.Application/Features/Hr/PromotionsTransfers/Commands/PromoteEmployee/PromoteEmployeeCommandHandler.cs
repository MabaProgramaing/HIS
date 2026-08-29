using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.Specifications;
using GreenLand.Application.Features.Hr.PromotionsTransfers.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PromotionsTransfers.Commands.PromoteEmployee;

/// <summary>
/// Genuinely new: the job-grade eligibility check and the salary-increase-to-<see cref="CompensationChangeRequest"/>
/// link. Everything else is direct reuse -- the position/assignment swap mirrors
/// <c>TransferEmployeeCommandHandler</c> exactly (same close-old/open-new <see cref="EmploymentAssignment"/>
/// period, same Position fill-status flips), and the resulting <see cref="EmploymentContract"/> revision
/// reuses Phase 2's version/supersede pattern the same way <c>ApproveCompensationChangeRequestCommandHandler</c>
/// already does. That contract revision happens unconditionally (carrying the new <see cref="Position"/>,
/// same salary) so spec §77's "automatically update Job/Position/Grade" takes effect immediately, exactly
/// like a plain transfer -- salary only changes once Finance approves the linked
/// <see cref="CompensationChangeRequest"/> through Phase 9's existing chain, which by then reads this
/// already-revised contract's <see cref="EmploymentContract.PositionId"/>, so the two stay consistent
/// without this handler touching a single line of Phase 9's own approval code.
/// </summary>
public sealed class PromoteEmployeeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<PromoteEmployeeCommand, Result<PromoteEmployeeResultDto>>
{
    public async Task<Result<PromoteEmployeeResultDto>> Handle(PromoteEmployeeCommand request, CancellationToken cancellationToken)
    {
        var employeeRepository = unitOfWork.Repository<Employee>();
        var employee = await employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<PromoteEmployeeResultDto>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (employee.EmploymentStatus is EmploymentStatus.Terminated or EmploymentStatus.Retired or EmploymentStatus.Deceased)
            return Result.Failure<PromoteEmployeeResultDto>(Error.Conflict("Employee.Terminated", "Cannot promote an employee who has already left the organization."));

        if (request.NewPositionId == employee.CurrentPositionId)
            return Result.Failure<PromoteEmployeeResultDto>(Error.Validation("Promotion.SamePosition", "The new position must differ from the employee's current position."));

        if (request.NewManagerId == request.EmployeeId)
            return Result.Failure<PromoteEmployeeResultDto>(Error.Validation("Employee.InvalidManager", "An employee cannot manage themselves."));

        if (request.NewManagerId is not null && !await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.NewManagerId, cancellationToken))
            return Result.Failure<PromoteEmployeeResultDto>(Error.Validation("Employee.InvalidManager", "The specified manager does not exist."));

        var positionRepository = unitOfWork.Repository<Position>();
        var currentPosition = await positionRepository.GetByIdAsync(employee.CurrentPositionId, cancellationToken);
        var newPosition = await positionRepository.GetByIdAsync(request.NewPositionId, cancellationToken);

        if (newPosition is null)
            return Result.Failure<PromoteEmployeeResultDto>(Error.Validation("Promotion.InvalidPosition", "The specified position does not exist."));

        if (newPosition.Status is not PositionStatus.Vacant)
            return Result.Failure<PromoteEmployeeResultDto>(Error.Conflict("Promotion.PositionNotVacant", "The specified position is not vacant."));

        if (currentPosition?.JobGradeId is null || newPosition.JobGradeId is null)
        {
            return Result.Failure<PromoteEmployeeResultDto>(Error.Conflict(
                "Promotion.MissingJobGrade", "Both the current and new positions must have a job grade assigned to validate promotion eligibility."));
        }

        var grades = await dbContext.JobGrades.AsNoTracking()
            .Where(g => g.Id == currentPosition.JobGradeId || g.Id == newPosition.JobGradeId)
            .ToDictionaryAsync(g => g.Id, cancellationToken);

        if (!grades.TryGetValue(currentPosition.JobGradeId.Value, out var currentGrade) || !grades.TryGetValue(newPosition.JobGradeId.Value, out var newGrade))
            return Result.Failure<PromoteEmployeeResultDto>(Error.Conflict("Promotion.InvalidJobGrade", "One of the positions references a job grade that no longer exists."));

        if (newGrade.Level <= currentGrade.Level)
        {
            return Result.Failure<PromoteEmployeeResultDto>(Error.Validation(
                "Promotion.NotHigherGrade", "The new position's job grade must be higher than the employee's current job grade."));
        }

        var currentAssignment = await dbContext.EmploymentAssignments.AsNoTracking()
            .Where(a => a.EmployeeId == request.EmployeeId && a.EffectiveTo == null)
            .FirstOrDefaultAsync(cancellationToken);

        if (currentAssignment is not null && request.EffectiveDate <= currentAssignment.EffectiveFrom)
        {
            return Result.Failure<PromoteEmployeeResultDto>(Error.Validation(
                "Promotion.InvalidEffectiveDate", "The effective date must be after the start of the employee's current assignment."));
        }

        var activeContract = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == request.EmployeeId && c.Status == ContractStatus.Active)
            .OrderByDescending(c => c.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeContract is null)
            return Result.Failure<PromoteEmployeeResultDto>(Error.Conflict("Promotion.NoActiveContract", "This employee has no active contract to revise."));

        var oldSalary = activeContract.BaseSalary ?? 0;

        if (request.ProposedSalary is not null && request.ProposedSalary.Value <= oldSalary)
        {
            return Result.Failure<PromoteEmployeeResultDto>(Error.Validation(
                "Promotion.ProposedSalaryTooLow", "Proposed salary must be greater than the employee's current salary."));
        }

        // Position/assignment swap -- identical shape to TransferEmployeeCommandHandler.
        currentPosition.MarkVacant();
        positionRepository.Update(currentPosition);

        newPosition.MarkFilled();
        positionRepository.Update(newPosition);

        if (currentAssignment is not null)
        {
            var assignmentRepository = unitOfWork.Repository<EmploymentAssignment>();
            var tracked = await assignmentRepository.GetByIdAsync(currentAssignment.Id, cancellationToken);
            tracked?.Close(request.EffectiveDate.AddDays(-1));

            if (tracked is not null)
                assignmentRepository.Update(tracked);
        }

        var newAssignment = EmploymentAssignment.Open(
            employee.Id, request.NewPositionId, request.NewManagerId, employee.Fte, request.EffectiveDate, request.Reason, AssignmentChangeType.Promotion);

        await unitOfWork.Repository<EmploymentAssignment>().AddAsync(newAssignment, cancellationToken);

        employee.AssignTo(request.NewPositionId, request.NewManagerId, employee.Fte);
        employeeRepository.Update(employee);

        // Contract revision -- reuses Phase 2's version/supersede pattern, the same way
        // ApproveCompensationChangeRequestCommandHandler and AdvanceSalaryStepCommandHandler already do
        // independently. Carries the new position forward at the SAME salary; the salary itself only
        // changes once (and if) the linked CompensationChangeRequest below is approved.
        var contractRepository = unitOfWork.Repository<EmploymentContract>();
        var newContractNumber = $"{activeContract.ContractNumber}-R{activeContract.Version + 1}";

        if (await contractRepository.FirstOrDefaultAsync(new ContractByNumberSpec(newContractNumber), cancellationToken) is not null)
        {
            var candidate = $"{newContractNumber}-{Guid.NewGuid():N}";
            newContractNumber = candidate.Length > 64 ? candidate[..64] : candidate;
        }

        var newContract = EmploymentContract.Create(
            newContractNumber,
            activeContract.EmployeeId,
            request.NewPositionId,
            activeContract.ContractType,
            activeContract.StartDate,
            activeContract.EndDate,
            activeContract.ProbationMonths,
            activeContract.NoticePeriodDays,
            activeContract.BaseSalary,
            activeContract.AllowancesTotal,
            activeContract.WorkHoursPerWeek,
            activeContract.Clauses,
            activeContract.Version + 1,
            activeContract.Id,
            ContractRevisionType.Amendment,
            salaryStepId: null,
            currency: activeContract.Currency);

        newContract.Activate();

        var trackedActiveContract = await contractRepository.GetByIdAsync(activeContract.Id, cancellationToken);
        trackedActiveContract!.MarkSuperseded();
        contractRepository.Update(trackedActiveContract);

        await contractRepository.AddAsync(newContract, cancellationToken);

        Guid? compensationChangeRequestId = null;

        if (request.ProposedSalary is not null)
        {
            // "Performance" input to Compensation Review (spec §77) -- reads the employee's latest
            // submitted PerformanceReview.OverallScore (1.0-5.0) and rescales it to the 0-100 range
            // CompensationChangeRequest.PerformanceScore already expects, closing the honest gap Phase 9
            // flagged ("no real Performance module exists yet") now that one actually does. Left null
            // when no review exists yet, exactly like Phase 9's own manual-entry fallback.
            var latestReview = await dbContext.PerformanceReviews.AsNoTracking()
                .Where(r => r.EmployeeId == request.EmployeeId && r.OverallScore != null)
                .OrderByDescending(r => r.SubmittedAt)
                .FirstOrDefaultAsync(cancellationToken);

            var performanceScore = latestReview?.OverallScore is { } score ? score * 20m : (decimal?)null;

            var compRequest = CompensationChangeRequest.Create(
                request.EmployeeId, CompensationChangeType.Promotion, oldSalary, request.ProposedSalary.Value,
                request.EffectiveDate, request.Justification, performanceScore, request.DepartmentBudgetAmount);

            await unitOfWork.Repository<CompensationChangeRequest>().AddAsync(compRequest, cancellationToken);
            compensationChangeRequestId = compRequest.Id;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new PromoteEmployeeResultDto(employee.Id, request.NewPositionId, newContract.Id, compensationChangeRequestId));
    }
}
