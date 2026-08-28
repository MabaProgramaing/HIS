using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Integration.HrPrivilege;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.ApprovePrivilegeRequestStage;

/// <summary>
/// Advances a privilege request through the governance chain (spec §11.3: Credential Review → Department
/// Head → Medical Director → Credentials Committee → Medical Executive Committee). Once the final stage
/// clears, this creates the employee's actual <see cref="PrivilegeHistory"/> grant in the same
/// transaction -- the request becoming Approved and the grant existing are never out of sync.
/// </summary>
public sealed class ApprovePrivilegeRequestStageCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApprovePrivilegeRequestStageCommand, Result>
{
    public async Task<Result> Handle(ApprovePrivilegeRequestStageCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PrivilegeRequest>();
        var privilegeRequest = await repository.GetByIdAsync(request.PrivilegeRequestId, cancellationToken);

        if (privilegeRequest is null)
            return Result.Failure(Error.NotFound("PrivilegeRequest.NotFound", $"Privilege request '{request.PrivilegeRequestId}' was not found."));

        if (privilegeRequest.Status != PrivilegeRequestStatus.PendingApproval || privilegeRequest.CurrentApprovalStage is null)
            return Result.Failure(Error.Conflict("PrivilegeRequest.NotPendingApproval", "This request is not awaiting approval."));

        // Once the shared workflow platform has actually started an instance for this request, it owns the
        // decision until a terminal outcome comes back through ApplyPrivilegeWorkflowOutcomeHandler (which
        // calls this same handler directly -- by then the instance is terminal and this check passes).
        if (await PrivilegeWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, privilegeRequest.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "PrivilegeRequest.RoutedThroughWorkflowPlatform",
                "This request is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        var approverExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is not null;

        if (!approverExists)
            return Result.Failure(Error.Validation("PrivilegeRequest.InvalidApprover", "The specified approver does not exist."));

        if (request.ApproverId == privilegeRequest.EmployeeId)
            return Result.Failure(Error.Forbidden("PrivilegeRequest.CannotApproveOwnRequest", "You cannot approve your own privilege request."));

        var stage = privilegeRequest.CurrentApprovalStage.Value;
        var now = dateTimeProvider.UtcNow;

        if (request.CommitteeDecisionId is not null)
        {
            if (stage is not (PrivilegeApprovalStage.CredentialsCommittee or PrivilegeApprovalStage.MedicalExecutiveCommittee))
                return Result.Failure(Error.Validation(
                    "PrivilegeRequest.CommitteeDecisionNotApplicable",
                    "A committee decision can only back the Credentials Committee or Medical Executive Committee stage."));

            var committeeDecision = await unitOfWork.Repository<CommitteeDecision>().GetByIdAsync(request.CommitteeDecisionId.Value, cancellationToken);

            if (committeeDecision is null)
                return Result.Failure(Error.NotFound("CommitteeDecision.NotFound", $"Committee decision '{request.CommitteeDecisionId}' was not found."));

            if (committeeDecision.CaseReferenceType != nameof(PrivilegeRequest) || committeeDecision.CaseReferenceId != privilegeRequest.Id)
                return Result.Failure(Error.Validation(
                    "PrivilegeRequest.CommitteeDecisionMismatch", "The referenced committee decision does not correspond to this privilege request."));

            if (committeeDecision.DecisionOutcome is not (CommitteeDecisionOutcome.Approved or CommitteeDecisionOutcome.ConditionallyApproved))
                return Result.Failure(Error.Conflict(
                    "PrivilegeRequest.CommitteeDecisionNotApproving", "The referenced committee decision does not represent an approval."));
        }

        privilegeRequest.AdvanceApproval();
        repository.Update(privilegeRequest);

        var approval = PrivilegeApproval.Create(
            privilegeRequest.Id, stage, request.ApproverId, ApprovalDecision.Approved, request.Comments, now, request.CommitteeDecisionId);
        await unitOfWork.Repository<PrivilegeApproval>().AddAsync(approval, cancellationToken);

        if (privilegeRequest.Status == PrivilegeRequestStatus.Approved)
        {
            var grant = PrivilegeHistory.Create(
                privilegeRequest.EmployeeId, privilegeRequest.ClinicalPrivilegeId, privilegeRequest.Id,
                DateOnly.FromDateTime(now.UtcDateTime.Date), null, null);

            await unitOfWork.Repository<PrivilegeHistory>().AddAsync(grant, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
