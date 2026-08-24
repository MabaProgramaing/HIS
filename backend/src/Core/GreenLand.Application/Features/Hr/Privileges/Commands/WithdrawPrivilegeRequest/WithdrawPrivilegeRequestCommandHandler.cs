using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.WithdrawPrivilegeRequest;

public sealed class WithdrawPrivilegeRequestCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<WithdrawPrivilegeRequestCommand, Result>
{
    public async Task<Result> Handle(WithdrawPrivilegeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PrivilegeRequest>();
        var privilegeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (privilegeRequest is null)
            return Result.Failure(Error.NotFound("PrivilegeRequest.NotFound", $"Privilege request '{request.Id}' was not found."));

        if (privilegeRequest.Status is not (PrivilegeRequestStatus.Draft or PrivilegeRequestStatus.PendingApproval))
            return Result.Failure(Error.Conflict("PrivilegeRequest.CannotWithdraw", "Only a draft or pending request can be withdrawn."));

        privilegeRequest.Withdraw();

        repository.Update(privilegeRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
