using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;
using BillingCostCenter = GreenLand.Domain.Entities.Billing.CostCenter;

namespace GreenLand.Application.Features.Billing.CostCenters.Commands.CreateCostCenter;

public sealed class CreateCostCenterCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateCostCenterCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCostCenterCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.BillingCostCenters.AsNoTracking().AnyAsync(c => c.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("CostCenter.CodeTaken", $"Cost center code '{code}' is already in use."));

        if (request.ParentCostCenterId is { } parentId)
        {
            var parentExists = await dbContext.BillingCostCenters.AsNoTracking().AnyAsync(c => c.Id == parentId, cancellationToken);

            if (!parentExists)
                return Result.Failure<Guid>(Error.NotFound("CostCenter.ParentNotFound", $"Parent cost center '{parentId}' was not found."));
        }

        var costCenter = BillingCostCenter.Create(request.Code, request.Name, request.ParentCostCenterId);

        await unitOfWork.Repository<BillingCostCenter>().AddAsync(costCenter, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(costCenter.Id);
    }
}
