using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax.Commands.CreateTaxCode;

public sealed class CreateTaxCodeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateTaxCodeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateTaxCodeCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.TaxCodes.AsNoTracking().AnyAsync(t => t.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("TaxCode.CodeTaken", $"Tax code '{code}' is already in use."));

        TaxCode taxCode;

        try
        {
            taxCode = TaxCode.Create(request.Code, request.Name, request.Rate, request.EffectiveFrom, request.EffectiveTo);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("TaxCode.Invalid", ex.Message));
        }

        await unitOfWork.Repository<TaxCode>().AddAsync(taxCode, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(taxCode.Id);
    }
}
