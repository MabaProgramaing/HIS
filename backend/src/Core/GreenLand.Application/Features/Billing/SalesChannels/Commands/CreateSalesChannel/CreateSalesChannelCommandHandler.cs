using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesChannels.Commands.CreateSalesChannel;

public sealed class CreateSalesChannelCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSalesChannelCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSalesChannelCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.SalesChannels.AsNoTracking().AnyAsync(x => x.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("SalesChannel.CodeTaken", $"Sales channel code '{code}' is already in use."));

        var entity = SalesChannel.Create(request.Code, request.Name);

        await unitOfWork.Repository<SalesChannel>().AddAsync(entity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entity.Id);
    }
}
