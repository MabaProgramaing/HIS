using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.FiscalPeriods.Commands.SoftCloseFiscalPeriod;

public sealed class SoftCloseFiscalPeriodCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SoftCloseFiscalPeriodCommand, Result>
{
    public async Task<Result> Handle(SoftCloseFiscalPeriodCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<FiscalPeriod>();
        var fiscalPeriod = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (fiscalPeriod is null)
            return Result.Failure(Error.NotFound("FiscalPeriod.NotFound", $"Fiscal period '{request.Id}' was not found."));

        try
        {
            fiscalPeriod.SoftClose();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("FiscalPeriod.InvalidTransition", ex.Message));
        }

        repository.Update(fiscalPeriod);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
