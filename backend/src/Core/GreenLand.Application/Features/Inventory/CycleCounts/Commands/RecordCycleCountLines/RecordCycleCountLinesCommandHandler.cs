using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.RecordCycleCountLines;

public sealed class RecordCycleCountLinesCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<RecordCycleCountLinesCommand, Result>
{
    public async Task<Result> Handle(RecordCycleCountLinesCommand request, CancellationToken cancellationToken)
    {
        var cycleCount = await dbContext.CycleCounts
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (cycleCount is null)
            return Result.Failure(Error.NotFound("CycleCount.NotFound", $"Cycle count '{request.Id}' was not found."));

        var lineIds = cycleCount.Lines.Select(l => l.Id).ToHashSet();
        var unknownLineIds = request.Lines.Select(l => l.LineId).Where(id => !lineIds.Contains(id)).ToList();

        if (unknownLineIds.Count > 0)
        {
            return Result.Failure(Error.Validation(
                "CycleCount.InvalidLine", "One or more specified lines do not belong to this cycle count."));
        }

        try
        {
            foreach (var line in request.Lines)
                cycleCount.RecordCount(line.LineId, line.CountedQuantity);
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
