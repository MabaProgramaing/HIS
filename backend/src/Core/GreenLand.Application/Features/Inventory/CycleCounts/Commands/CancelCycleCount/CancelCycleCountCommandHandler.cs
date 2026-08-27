using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.CancelCycleCount;

public sealed class CancelCycleCountCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<CancelCycleCountCommand, Result>
{
    public async Task<Result> Handle(CancelCycleCountCommand request, CancellationToken cancellationToken)
    {
        var cycleCount = await dbContext.CycleCounts.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (cycleCount is null)
            return Result.Failure(Error.NotFound("CycleCount.NotFound", $"Cycle count '{request.Id}' was not found."));

        try
        {
            cycleCount.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CycleCount.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<CycleCount>().Update(cycleCount);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
