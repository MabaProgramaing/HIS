using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PeriodClosing.Commands.CreatePeriodClosingChecklist;

public sealed class CreatePeriodClosingChecklistCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<CreatePeriodClosingChecklistCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePeriodClosingChecklistCommand request, CancellationToken cancellationToken)
    {
        var fiscalPeriodExists = await dbContext.FiscalPeriods.AsNoTracking().AnyAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);

        if (!fiscalPeriodExists)
            return Result.Failure<Guid>(Error.Validation("PeriodClosingChecklist.InvalidFiscalPeriod", "The specified fiscal period does not exist."));

        var alreadyExists = await dbContext.PeriodClosingChecklists.AsNoTracking().AnyAsync(c => c.FiscalPeriodId == request.FiscalPeriodId, cancellationToken);

        if (alreadyExists)
            return Result.Failure<Guid>(Error.Conflict("PeriodClosingChecklist.AlreadyExists", "This fiscal period already has a closing checklist."));

        var checklist = PeriodClosingChecklist.CreateForPeriod(request.FiscalPeriodId);

        await unitOfWork.Repository<PeriodClosingChecklist>().AddAsync(checklist, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(checklist.Id);
    }
}
