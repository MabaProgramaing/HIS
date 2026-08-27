using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.FiscalYears.Commands.CloseFiscalYear;

public sealed class CloseFiscalYearCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CloseFiscalYearCommand, Result>
{
    public async Task<Result> Handle(CloseFiscalYearCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FiscalYear>();
        var fiscalYear = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (fiscalYear is null)
            return Result.Failure(Error.NotFound("FiscalYear.NotFound", $"Fiscal year '{request.Id}' was not found."));

        try
        {
            fiscalYear.Close();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("FiscalYear.InvalidTransition", ex.Message));
        }

        repository.Update(fiscalYear);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
