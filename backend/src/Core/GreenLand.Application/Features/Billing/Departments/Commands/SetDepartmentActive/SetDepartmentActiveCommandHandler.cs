using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Departments.Commands.SetDepartmentActive;

public sealed class SetDepartmentActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetDepartmentActiveCommand, Result>
{
    public async Task<Result> Handle(SetDepartmentActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Department>();

        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("Department.NotFound", $"Department '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
