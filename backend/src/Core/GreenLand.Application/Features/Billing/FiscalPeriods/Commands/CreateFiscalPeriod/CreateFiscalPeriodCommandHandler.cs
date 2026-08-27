using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FiscalPeriods.Commands.CreateFiscalPeriod;

public sealed class CreateFiscalPeriodCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateFiscalPeriodCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateFiscalPeriodCommand request, CancellationToken cancellationToken)
    {
        var fiscalYearExists = await dbContext.FiscalYears.AsNoTracking()
            .AnyAsync(y => y.Id == request.FiscalYearId, cancellationToken);

        if (!fiscalYearExists)
            return Result.Failure<Guid>(Error.Validation("FiscalPeriod.InvalidFiscalYear", "The specified fiscal year does not exist."));

        FiscalPeriod fiscalPeriod;

        try
        {
            fiscalPeriod = FiscalPeriod.Create(request.FiscalYearId, request.Name, request.StartDate, request.EndDate);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("FiscalPeriod.InvalidDates", ex.Message));
        }

        await unitOfWork.Repository<FiscalPeriod>().AddAsync(fiscalPeriod, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(fiscalPeriod.Id);
    }
}
