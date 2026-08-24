using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Privileges.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.CreateClinicalPrivilege;

public sealed class CreateClinicalPrivilegeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateClinicalPrivilegeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateClinicalPrivilegeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicalPrivilege>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new ClinicalPrivilegeByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("ClinicalPrivilege.CodeTaken", $"Privilege code '{code}' is already in use."));

        var privilege = ClinicalPrivilege.Create(request.Code, request.Name, request.Description, request.Specialty, request.RequiredCredentialCategory);

        await repository.AddAsync(privilege, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(privilege.Id);
    }
}
