using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Projects.Commands.SetProjectActive;

public sealed class SetProjectActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetProjectActiveCommand, Result>
{
    public async Task<Result> Handle(SetProjectActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Project>();

        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("Project.NotFound", $"Project '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
