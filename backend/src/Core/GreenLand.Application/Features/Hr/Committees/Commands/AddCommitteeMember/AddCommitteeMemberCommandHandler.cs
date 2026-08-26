using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Committees.Commands.AddCommitteeMember;

public sealed class AddCommitteeMemberCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddCommitteeMemberCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddCommitteeMemberCommand request, CancellationToken cancellationToken)
    {
        var committee = await unitOfWork.Repository<Committee>().GetByIdAsync(request.CommitteeId, cancellationToken);

        if (committee is null)
            return Result.Failure<Guid>(Error.NotFound("Committee.NotFound", $"Committee '{request.CommitteeId}' was not found."));

        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("Committee.InvalidEmployee", "The specified employee does not exist."));

        var alreadyActiveMember = await dbContext.CommitteeMembers.AsNoTracking()
            .AnyAsync(m => m.CommitteeId == request.CommitteeId && m.EmployeeId == request.EmployeeId && m.IsActive, cancellationToken);

        if (alreadyActiveMember)
            return Result.Failure<Guid>(Error.Conflict("Committee.AlreadyMember", "This employee is already an active member of this committee."));

        var member = CommitteeMember.Create(request.CommitteeId, request.EmployeeId, request.Role);

        await unitOfWork.Repository<CommitteeMember>().AddAsync(member, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(member.Id);
    }
}
