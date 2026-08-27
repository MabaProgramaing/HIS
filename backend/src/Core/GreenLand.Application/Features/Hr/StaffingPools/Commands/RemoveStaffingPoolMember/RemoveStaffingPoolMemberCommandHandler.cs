using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.RemoveStaffingPoolMember;

public sealed class RemoveStaffingPoolMemberCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RemoveStaffingPoolMemberCommand, Result>
{
    public async Task<Result> Handle(RemoveStaffingPoolMemberCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<StaffingPoolMember>();
        var member = await repository.GetByIdAsync(request.MemberId, cancellationToken);

        if (member is null)
            return Result.Failure(Error.NotFound("StaffingPoolMember.NotFound", $"Staffing pool member '{request.MemberId}' was not found."));

        member.Deactivate();
        repository.Update(member);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
