using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.AssignSalespersonToTeam;

public sealed class AssignSalespersonToTeamCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AssignSalespersonToTeamCommand, Result>
{
    public async Task<Result> Handle(AssignSalespersonToTeamCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Salesperson>();
        var salesperson = await repository.GetByIdAsync(request.SalespersonId, cancellationToken);

        if (salesperson is null)
            return Result.Failure(Error.NotFound("Salesperson.NotFound", $"Salesperson '{request.SalespersonId}' was not found."));

        if (request.SalesTeamId is { } teamId)
        {
            var team = await dbContext.SalesTeams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == teamId, cancellationToken);

            if (team is null || !team.IsActive)
                return Result.Failure(Error.Validation(
                    "Salesperson.InvalidTeam", $"Sales team must exist and be active (was {(team is null ? "not found" : team.Code)})."));
        }

        salesperson.AssignTeam(request.SalesTeamId);
        repository.Update(salesperson);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
