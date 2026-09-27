using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Companies.Commands.SetCompanyReportingCurrency;

public sealed class SetCompanyReportingCurrencyCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetCompanyReportingCurrencyCommand, Result>
{
    public async Task<Result> Handle(SetCompanyReportingCurrencyCommand request, CancellationToken cancellationToken)
    {
        var entity = await dbContext.Companies.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("Company.NotFound", $"Company '{request.Id}' was not found."));

        if (!string.IsNullOrWhiteSpace(request.CurrencyCode))
        {
            var code = request.CurrencyCode.Trim().ToUpperInvariant();

            if (!await dbContext.Currencies.AsNoTracking().AnyAsync(c => c.Code == code && c.IsActive, cancellationToken))
                return Result.Failure(Error.Validation("Company.InvalidReportingCurrency", $"Currency '{code}' does not exist or is deactivated."));
        }

        entity.SetReportingCurrency(request.CurrencyCode);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
