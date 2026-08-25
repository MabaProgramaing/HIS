using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.ProfitCenters.Commands.CreateProfitCenter;

public sealed class CreateProfitCenterCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateProfitCenterCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateProfitCenterCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.ProfitCenters.AsNoTracking().AnyAsync(p => p.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("ProfitCenter.CodeTaken", $"Profit center code '{code}' is already in use."));

        var profitCenter = ProfitCenter.Create(request.Code, request.Name);

        await unitOfWork.Repository<ProfitCenter>().AddAsync(profitCenter, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(profitCenter.Id);
    }
}
