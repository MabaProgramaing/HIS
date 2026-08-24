using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.SubmitPrivilegeRequestForApproval;

public sealed class SubmitPrivilegeRequestForApprovalCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SubmitPrivilegeRequestForApprovalCommand, Result>
{
    public async Task<Result> Handle(SubmitPrivilegeRequestForApprovalCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PrivilegeRequest>();
        var privilegeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (privilegeRequest is null)
            return Result.Failure(Error.NotFound("PrivilegeRequest.NotFound", $"Privilege request '{request.Id}' was not found."));

        if (privilegeRequest.Status != PrivilegeRequestStatus.Draft)
            return Result.Failure(Error.Conflict("PrivilegeRequest.NotDraft", "Only a draft request can be submitted for approval."));

        privilegeRequest.SubmitForApproval();

        repository.Update(privilegeRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
