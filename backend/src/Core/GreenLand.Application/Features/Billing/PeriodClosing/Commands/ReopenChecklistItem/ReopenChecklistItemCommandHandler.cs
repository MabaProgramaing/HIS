using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PeriodClosing.Commands.ReopenChecklistItem;

public sealed class ReopenChecklistItemCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<ReopenChecklistItemCommand, Result>
{
    public async Task<Result> Handle(ReopenChecklistItemCommand request, CancellationToken cancellationToken)
    {
        var checklist = await dbContext.PeriodClosingChecklists.Include(c => c.Items).FirstOrDefaultAsync(c => c.Id == request.ChecklistId, cancellationToken);

        if (checklist is null)
            return Result.Failure(Error.NotFound("PeriodClosingChecklist.NotFound", $"Checklist '{request.ChecklistId}' was not found."));

        try
        {
            checklist.ReopenItem(request.TaskType);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PeriodClosingChecklist.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<PeriodClosingChecklist>().Update(checklist);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
