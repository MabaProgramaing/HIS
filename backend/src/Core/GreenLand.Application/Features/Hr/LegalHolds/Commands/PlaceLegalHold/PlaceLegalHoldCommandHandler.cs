using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LegalHolds.Commands.PlaceLegalHold;

public sealed class PlaceLegalHoldCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PlaceLegalHoldCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(PlaceLegalHoldCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.EmployeeId, cancellationToken);
        if (!employeeExists)
            return Result.Failure<Guid>(Error.NotFound("LegalHold.EmployeeNotFound", $"Employee '{request.EmployeeId}' was not found."));

        var alreadyOnHold = await dbContext.LegalHolds.AsNoTracking()
            .AnyAsync(h => h.EmployeeId == request.EmployeeId && h.LiftedAt == null, cancellationToken);

        if (alreadyOnHold)
            return Result.Failure<Guid>(Error.Conflict("LegalHold.AlreadyActive", "This employee already has an active legal hold."));

        var hold = LegalHold.Create(request.EmployeeId, request.Reason, request.CaseReference, currentUser.UserId ?? Guid.Empty, dateTimeProvider.UtcNow);
        await unitOfWork.Repository<LegalHold>().AddAsync(hold, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(hold.Id);
    }
}
