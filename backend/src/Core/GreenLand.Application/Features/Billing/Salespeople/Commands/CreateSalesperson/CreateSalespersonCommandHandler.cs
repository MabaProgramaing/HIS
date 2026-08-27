using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.CreateSalesperson;

public sealed class CreateSalespersonCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSalespersonCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalespersonCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.Salespeople.AsNoTracking().AnyAsync(s => s.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("Salesperson.CodeTaken", $"Salesperson code '{code}' is already in use."));

        Salesperson salesperson;

        try
        {
            salesperson = Salesperson.Create(request.Code, request.Name, request.Email, request.CommissionPercentage);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Salesperson.Invalid", ex.Message));
        }

        await unitOfWork.Repository<Salesperson>().AddAsync(salesperson, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(salesperson.Id);
    }
}
