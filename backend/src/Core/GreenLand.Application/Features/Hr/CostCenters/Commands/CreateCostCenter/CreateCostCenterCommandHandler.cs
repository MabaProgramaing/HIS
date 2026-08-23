using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CostCenters.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CostCenters.Commands.CreateCostCenter;

public sealed class CreateCostCenterCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateCostCenterCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCostCenterCommand request, CancellationToken cancellationToken)
    {
        var facilityExists = await dbContext.Facilities.AsNoTracking()
            .AnyAsync(f => f.Id == request.FacilityId, cancellationToken);

        if (!facilityExists)
            return Result.Failure<Guid>(Error.Validation("CostCenter.InvalidFacility", "The specified facility does not exist."));

        var repository = unitOfWork.Repository<CostCenter>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new CostCenterByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("CostCenter.CodeTaken", $"Cost center code '{code}' is already in use."));

        var costCenter = CostCenter.Create(request.FacilityId, request.Code, request.Name, request.ArabicName);

        await repository.AddAsync(costCenter, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(costCenter.Id);
    }
}
