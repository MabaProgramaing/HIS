using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.CreatePrivilegeRequest;

public sealed class CreatePrivilegeRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreatePrivilegeRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePrivilegeRequestCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);

        if (!employeeExists)
            return Result.Failure<Guid>(Error.Validation("PrivilegeRequest.InvalidEmployee", "The specified employee does not exist."));

        var privilege = await dbContext.ClinicalPrivileges.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.ClinicalPrivilegeId, cancellationToken);

        if (privilege is null)
            return Result.Failure<Guid>(Error.Validation("PrivilegeRequest.InvalidPrivilege", "The specified clinical privilege does not exist."));

        if (!privilege.IsActive)
            return Result.Failure<Guid>(Error.Conflict("PrivilegeRequest.PrivilegeInactive", "This clinical privilege is not active."));

        var privilegeRequest = PrivilegeRequest.Create(
            request.EmployeeId, request.ClinicalPrivilegeId, request.PrivilegeType, request.Justification, request.SupportingEvidence);

        await unitOfWork.Repository<PrivilegeRequest>().AddAsync(privilegeRequest, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(privilegeRequest.Id);
    }
}
