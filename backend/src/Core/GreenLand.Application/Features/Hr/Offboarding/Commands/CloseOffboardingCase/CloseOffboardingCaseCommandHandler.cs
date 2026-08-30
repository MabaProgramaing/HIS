using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CloseOffboardingCase;

/// <summary>
/// The only point <see cref="Employee.EmploymentStatus"/> actually transitions to
/// <see cref="EmploymentStatus.Terminated"/> through the real offboarding workflow (spec §97) -- the
/// pre-existing <c>SetEmployeeStatusCommand</c> can still do this directly (see its own doc-comment, which
/// explicitly named this phase as the real replacement); both remain callable since removing HR's blunt
/// override was not asked for. Mirrors <c>SetEmployeeStatusCommandHandler</c>'s position-vacating side
/// effect exactly, then goes further: terminates the employee's active/suspended <see cref="EmploymentContract"/>
/// (composing the same guard <c>TerminateContractCommandHandler</c> checks, inline) and closes the open
/// <see cref="EmploymentAssignment"/> period -- the same "close the current period" step
/// <c>TransferEmployeeCommandHandler</c> already performs for a transfer.
/// </summary>
public sealed class CloseOffboardingCaseCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CloseOffboardingCaseCommand, Result>
{
    public async Task<Result> Handle(CloseOffboardingCaseCommand request, CancellationToken cancellationToken)
    {
        var caseRepository = unitOfWork.Repository<OffboardingCase>();
        var offboardingCase = await caseRepository.GetByIdAsync(request.CaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.CaseId}' was not found."));

        if (offboardingCase.Status != OffboardingCaseStatus.FinalSettlementApproved)
            return Result.Failure(Error.Conflict("OffboardingCase.SettlementNotApproved", "Only a case with an approved final settlement can be closed."));

        var hasOpenClearances = await dbContext.OffboardingClearances.AsNoTracking()
            .AnyAsync(c => c.OffboardingCaseId == request.CaseId && c.Status == OffboardingClearanceStatus.Pending, cancellationToken);

        if (hasOpenClearances)
            return Result.Failure(Error.Conflict("OffboardingCase.OpenClearances", "Cannot close a case while a clearance area is still pending."));

        var employeeRepository = unitOfWork.Repository<Employee>();
        var employee = await employeeRepository.GetByIdAsync(offboardingCase.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{offboardingCase.EmployeeId}' was not found."));

        var closedAt = dateTimeProvider.UtcNow;

        offboardingCase.Close(request.RehireEligible, request.RehireNotes, request.ClosureNotes, hasOpenClearances, closedAt);
        caseRepository.Update(offboardingCase);

        var wasTerminated = employee.EmploymentStatus is EmploymentStatus.Terminated or EmploymentStatus.Retired or EmploymentStatus.Deceased;

        if (!wasTerminated)
        {
            // A retirement or death gets its own precise status (P1 gap-analysis finding) instead of
            // being collapsed into the generic Terminated -- the case's own TerminationReason already
            // captures exactly this and was previously discarded once EmploymentStatus was set.
            var finalStatus = offboardingCase.TerminationReason switch
            {
                TerminationReason.Retirement => EmploymentStatus.Retired,
                TerminationReason.Death => EmploymentStatus.Deceased,
                _ => EmploymentStatus.Terminated
            };

            employee.ChangeStatus(finalStatus);
            employeeRepository.Update(employee);

            var positionRepository = unitOfWork.Repository<Position>();
            var position = await positionRepository.GetByIdAsync(employee.CurrentPositionId, cancellationToken);

            if (position is not null && position.Status is PositionStatus.Filled)
            {
                position.MarkVacant();
                positionRepository.Update(position);
            }
        }

        var activeContractSummary = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == employee.Id && (c.Status == ContractStatus.Active || c.Status == ContractStatus.Suspended))
            .OrderByDescending(c => c.StartDate)
            .Select(c => new { c.Id, c.StartDate })
            .FirstOrDefaultAsync(cancellationToken);

        if (activeContractSummary is not null && offboardingCase.LastWorkingDate >= activeContractSummary.StartDate)
        {
            var contractRepository = unitOfWork.Repository<EmploymentContract>();
            var trackedContract = await contractRepository.GetByIdAsync(activeContractSummary.Id, cancellationToken);

            if (trackedContract is not null && trackedContract.Status is ContractStatus.Active or ContractStatus.Suspended)
            {
                trackedContract.Terminate(offboardingCase.LastWorkingDate, offboardingCase.TerminationReason.ToString());
                contractRepository.Update(trackedContract);
            }
        }

        var openAssignment = await dbContext.EmploymentAssignments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.EmployeeId == employee.Id && a.EffectiveTo == null, cancellationToken);

        if (openAssignment is not null && openAssignment.EffectiveFrom <= offboardingCase.LastWorkingDate)
        {
            var assignmentRepository = unitOfWork.Repository<EmploymentAssignment>();
            var trackedAssignment = await assignmentRepository.GetByIdAsync(openAssignment.Id, cancellationToken);
            trackedAssignment?.Close(offboardingCase.LastWorkingDate);

            if (trackedAssignment is not null)
                assignmentRepository.Update(trackedAssignment);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
