using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesTeams.Commands.CreateSalesTeam;

public sealed class CreateSalesTeamCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSalesTeamCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalesTeamCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.SalesTeams.AsNoTracking().AnyAsync(t => t.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("SalesTeam.CodeTaken", $"Sales team code '{code}' is already in use."));

        SalesTeam team;

        try
        {
            team = SalesTeam.Create(request.Code, request.Name);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SalesTeam.Invalid", ex.Message));
        }

        await unitOfWork.Repository<SalesTeam>().AddAsync(team, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(team.Id);
    }
}
