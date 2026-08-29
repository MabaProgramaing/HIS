using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.SalesTeams.Commands.SetSalesTeamActive;

public sealed class SetSalesTeamActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetSalesTeamActiveCommand, Result>
{
    public async Task<Result> Handle(SetSalesTeamActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SalesTeam>();
        var team = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (team is null)
            return Result.Failure(Error.NotFound("SalesTeam.NotFound", $"Sales team '{request.Id}' was not found."));

        if (request.IsActive)
            team.Reactivate();
        else
            team.Deactivate();

        repository.Update(team);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
