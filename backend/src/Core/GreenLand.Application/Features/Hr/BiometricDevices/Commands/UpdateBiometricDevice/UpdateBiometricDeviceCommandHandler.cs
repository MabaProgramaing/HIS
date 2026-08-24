using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Commands.UpdateBiometricDevice;

public sealed class UpdateBiometricDeviceCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateBiometricDeviceCommand, Result>
{
    public async Task<Result> Handle(UpdateBiometricDeviceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BiometricDevice>();

        var device = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (device is null)
            return Result.Failure(Error.NotFound("BiometricDevice.NotFound", $"Biometric device '{request.Id}' was not found."));

        if (request.OrgUnitId is not null)
        {
            var orgUnitExists = await unitOfWork.Repository<OrgUnit>().GetByIdAsync(request.OrgUnitId.Value, cancellationToken) is not null;

            if (!orgUnitExists)
                return Result.Failure(Error.Validation("BiometricDevice.InvalidOrgUnit", "The specified org unit does not exist."));
        }

        device.Update(request.Name, request.Type, request.VendorName, request.IpAddress, request.Location, request.OrgUnitId);

        repository.Update(device);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
