using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.AssignSalespersonToTerritory;

public sealed class AssignSalespersonToTerritoryCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AssignSalespersonToTerritoryCommand, Result>
{
    public async Task<Result> Handle(AssignSalespersonToTerritoryCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Salesperson>();
        var salesperson = await repository.GetByIdAsync(request.SalespersonId, cancellationToken);

        if (salesperson is null)
            return Result.Failure(Error.NotFound("Salesperson.NotFound", $"Salesperson '{request.SalespersonId}' was not found."));

        if (request.SalesTerritoryId is { } territoryId)
        {
            var territory = await dbContext.SalesTerritories.AsNoTracking().FirstOrDefaultAsync(t => t.Id == territoryId, cancellationToken);

            if (territory is null || !territory.IsActive)
                return Result.Failure(Error.Validation(
                    "Salesperson.InvalidTerritory", $"Sales territory must exist and be active (was {(territory is null ? "not found" : territory.Code)})."));
        }

        salesperson.AssignTerritory(request.SalesTerritoryId);
        repository.Update(salesperson);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
