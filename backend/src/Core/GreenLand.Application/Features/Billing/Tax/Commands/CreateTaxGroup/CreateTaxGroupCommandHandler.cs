using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax.Commands.CreateTaxGroup;

public sealed class CreateTaxGroupCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateTaxGroupCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateTaxGroupCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.TaxGroups.AsNoTracking().AnyAsync(g => g.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("TaxGroup.CodeTaken", $"Tax group code '{code}' is already in use."));

        var group = TaxGroup.Create(request.Code, request.Name);

        await unitOfWork.Repository<TaxGroup>().AddAsync(group, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(group.Id);
    }
}
