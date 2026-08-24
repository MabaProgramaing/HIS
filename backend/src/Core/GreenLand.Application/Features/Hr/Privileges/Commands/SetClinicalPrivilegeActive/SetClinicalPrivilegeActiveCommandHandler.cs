using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.SetClinicalPrivilegeActive;

public sealed class SetClinicalPrivilegeActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetClinicalPrivilegeActiveCommand, Result>
{
    public async Task<Result> Handle(SetClinicalPrivilegeActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicalPrivilege>();
        var privilege = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (privilege is null)
            return Result.Failure(Error.NotFound("ClinicalPrivilege.NotFound", $"Privilege '{request.Id}' was not found."));

        if (request.IsActive)
            privilege.Activate();
        else
            privilege.Deactivate();

        repository.Update(privilege);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
