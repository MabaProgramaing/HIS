using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesTerritories.Commands.CreateSalesTerritory;

public sealed class CreateSalesTerritoryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSalesTerritoryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalesTerritoryCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.SalesTerritories.AsNoTracking().AnyAsync(t => t.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("SalesTerritory.CodeTaken", $"Sales territory code '{code}' is already in use."));

        SalesTerritory territory;

        try
        {
            territory = SalesTerritory.Create(request.Code, request.Name);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SalesTerritory.Invalid", ex.Message));
        }

        await unitOfWork.Repository<SalesTerritory>().AddAsync(territory, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(territory.Id);
    }
}
