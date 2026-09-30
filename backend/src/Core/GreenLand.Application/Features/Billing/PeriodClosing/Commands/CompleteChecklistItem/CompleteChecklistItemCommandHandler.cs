using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PeriodClosing.Commands.CompleteChecklistItem;

public sealed class CompleteChecklistItemCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteChecklistItemCommand, Result>
{
    public async Task<Result> Handle(CompleteChecklistItemCommand request, CancellationToken cancellationToken)
    {
        var checklist = await dbContext.PeriodClosingChecklists.Include(c => c.Items).FirstOrDefaultAsync(c => c.Id == request.ChecklistId, cancellationToken);

        if (checklist is null)
            return Result.Failure(Error.NotFound("PeriodClosingChecklist.NotFound", $"Checklist '{request.ChecklistId}' was not found."));

        try
        {
            checklist.CompleteItem(request.TaskType, currentUser.Username, dateTimeProvider.UtcNow, request.Notes);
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
