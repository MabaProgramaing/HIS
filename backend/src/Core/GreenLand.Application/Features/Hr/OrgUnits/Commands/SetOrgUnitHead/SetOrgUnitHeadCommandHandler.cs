using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.OrgUnits.Commands.SetOrgUnitHead;

public sealed class SetOrgUnitHeadCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetOrgUnitHeadCommand, Result>
{
    public async Task<Result> Handle(SetOrgUnitHeadCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OrgUnit>();

        var orgUnit = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (orgUnit is null)
            return Result.Failure(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.Id}' was not found."));

        if (request.EmployeeId is null)
        {
            orgUnit.ClearHead();
        }
        else
        {
            var employeeExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId.Value, cancellationToken) is not null;

            if (!employeeExists)
                return Result.Failure(Error.Validation("OrgUnit.InvalidHeadEmployee", "The specified employee does not exist."));

            orgUnit.SetHead(request.EmployeeId.Value);
        }

        repository.Update(orgUnit);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
