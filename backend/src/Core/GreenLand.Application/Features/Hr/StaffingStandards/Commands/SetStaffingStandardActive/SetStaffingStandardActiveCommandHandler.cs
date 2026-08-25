using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Commands.SetStaffingStandardActive;

public sealed class SetStaffingStandardActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetStaffingStandardActiveCommand, Result>
{
    public async Task<Result> Handle(SetStaffingStandardActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<StaffingStandard>();
        var standard = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (standard is null)
            return Result.Failure(Error.NotFound("StaffingStandard.NotFound", $"Staffing standard '{request.Id}' was not found."));

        if (request.IsActive)
            standard.Activate();
        else
            standard.Deactivate();

        repository.Update(standard);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
