using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Commands.UpdateStaffingStandard;

public sealed class UpdateStaffingStandardCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateStaffingStandardCommand, Result>
{
    public async Task<Result> Handle(UpdateStaffingStandardCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<StaffingStandard>();

        var standard = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (standard is null)
            return Result.Failure(Error.NotFound("StaffingStandard.NotFound", $"Staffing standard '{request.Id}' was not found."));

        standard.Update(request.MetricType, request.WorkloadUnitsPerStaff, request.EffectiveFrom, request.EffectiveTo);

        repository.Update(standard);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
