using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Committees.Commands.DeactivateCommitteeMember;

/// <summary>Deactivates a committee member rather than deleting the row, so a committee's historical
/// roster is never lost (see <see cref="CommitteeMember"/>'s own doc comment).</summary>
public sealed class DeactivateCommitteeMemberCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<DeactivateCommitteeMemberCommand, Result>
{
    public async Task<Result> Handle(DeactivateCommitteeMemberCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CommitteeMember>();
        var member = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (member is null)
            return Result.Failure(Error.NotFound("CommitteeMember.NotFound", $"Committee member '{request.Id}' was not found."));

        if (!member.IsActive)
            return Result.Failure(Error.Conflict("CommitteeMember.AlreadyInactive", "This committee member is already inactive."));

        member.Deactivate();
        repository.Update(member);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
