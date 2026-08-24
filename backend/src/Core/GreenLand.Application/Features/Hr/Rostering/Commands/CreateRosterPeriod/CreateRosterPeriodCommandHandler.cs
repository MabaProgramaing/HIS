using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.CreateRosterPeriod;

public sealed class CreateRosterPeriodCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateRosterPeriodCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRosterPeriodCommand request, CancellationToken cancellationToken)
    {
        var orgUnitExists = await unitOfWork.Repository<OrgUnit>().GetByIdAsync(request.OrgUnitId, cancellationToken) is not null;

        if (!orgUnitExists)
            return Result.Failure<Guid>(Error.Validation("RosterPeriod.InvalidOrgUnit", "The specified org unit does not exist."));

        var period = RosterPeriod.Create(request.OrgUnitId, request.PeriodStart, request.PeriodEnd);

        await unitOfWork.Repository<RosterPeriod>().AddAsync(period, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(period.Id);
    }
}
