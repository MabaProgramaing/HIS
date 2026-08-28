using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.CreateSalesTarget;

public sealed class CreateSalesTargetCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSalesTargetCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalesTargetCommand request, CancellationToken cancellationToken)
    {
        var salesperson = await dbContext.Salespeople.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SalespersonId, cancellationToken);

        if (salesperson is null || !salesperson.IsActive)
            return Result.Failure<Guid>(Error.Validation(
                "SalesTarget.InvalidSalesperson", $"Salesperson must exist and be active (was {(salesperson is null ? "not found" : salesperson.Code)})."));

        var fiscalPeriod = await dbContext.FiscalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod is null)
            return Result.Failure<Guid>(Error.Validation("SalesTarget.InvalidFiscalPeriod", "The specified fiscal period does not exist."));

        var alreadyExists = await dbContext.SalesTargets.AsNoTracking()
            .AnyAsync(t => t.SalespersonId == request.SalespersonId && t.FiscalPeriodId == request.FiscalPeriodId, cancellationToken);

        if (alreadyExists)
            return Result.Failure<Guid>(Error.Conflict(
                "SalesTarget.AlreadyExists", $"A target already exists for '{salesperson.Code}' in this fiscal period."));

        SalesTarget target;

        try
        {
            target = SalesTarget.Create(request.SalespersonId, request.FiscalPeriodId, request.TargetAmount);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("SalesTarget.Invalid", ex.Message));
        }

        await unitOfWork.Repository<SalesTarget>().AddAsync(target, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(target.Id);
    }
}
