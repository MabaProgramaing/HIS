using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.FiscalYears.Commands.CreateFiscalYear;

public sealed class CreateFiscalYearCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateFiscalYearCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateFiscalYearCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.FiscalYears.AsNoTracking().AnyAsync(y => y.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("FiscalYear.CodeTaken", $"Fiscal year code '{code}' is already in use."));

        FiscalYear fiscalYear;

        try
        {
            fiscalYear = FiscalYear.Create(request.Code, request.Name, request.StartDate, request.EndDate);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("FiscalYear.InvalidDates", ex.Message));
        }

        await unitOfWork.Repository<FiscalYear>().AddAsync(fiscalYear, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(fiscalYear.Id);
    }
}
