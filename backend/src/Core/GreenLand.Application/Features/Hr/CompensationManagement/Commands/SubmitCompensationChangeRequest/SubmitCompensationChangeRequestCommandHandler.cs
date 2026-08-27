using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Workflows.Runtime;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.SubmitCompensationChangeRequest;

/// <summary>
/// Starting the "CompensationChangeRequest.Approval" <see cref="WorkflowDefinition"/> here (rather than
/// leaving the request sitting Pending with no engine watching it) means this fails clean with
/// <c>Workflow.NotConfigured</c> -- and, since this handler runs inside TransactionBehavior, rolls the
/// whole submit back -- until an administrator has actually published an active definition for that key.
/// That is the intentional, documented cost of not migration-seeding workflows (see the class doc on
/// <see cref="CompensationChangeRequest"/>), not a bug.
/// </summary>
public sealed class SubmitCompensationChangeRequestCommandHandler(IUnitOfWork unitOfWork, IWorkflowRuntime workflowRuntime)
    : IRequestHandler<SubmitCompensationChangeRequestCommand, Result>
{
    public const string WorkflowKey = "CompensationChangeRequest.Approval";

    public async Task<Result> Handle(SubmitCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CompensationChangeRequest>();
        var changeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (changeRequest is null)
            return Result.Failure(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        if (changeRequest.Status is not (CompensationRequestStatus.Draft or CompensationRequestStatus.ReturnedForModification))
            return Result.Failure(Error.Conflict("CompensationChangeRequest.NotDraft", "Only a draft or returned-for-modification request can be submitted for approval."));

        changeRequest.SubmitForApproval();
        repository.Update(changeRequest);

        var contextData = new Dictionary<string, object?>
        {
            ["ProposedSalary"] = changeRequest.ProposedSalary,
            ["CurrentSalary"] = changeRequest.CurrentSalary,
            ["PerformanceScore"] = changeRequest.PerformanceScore,
            ["DepartmentBudgetAmount"] = changeRequest.DepartmentBudgetAmount
        };

        // The request only tracks the employee it's ABOUT, not who proposed it -- see the class doc on
        // CompensationChangeRequest. The subject employee is the closest real identity to anchor
        // ManagerHierarchy-sourced steps against if a future workflow configuration uses that source.
        var startResult = await workflowRuntime.StartAsync(
            WorkflowKey, "CompensationChangeRequest", changeRequest.Id, changeRequest.EmployeeId, contextData, cancellationToken);

        if (startResult.IsFailure)
            return Result.Failure(startResult.FirstError);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
