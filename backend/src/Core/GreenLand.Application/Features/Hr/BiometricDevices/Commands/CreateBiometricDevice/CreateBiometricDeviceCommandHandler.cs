using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BiometricDevices.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Commands.CreateBiometricDevice;

public sealed class CreateBiometricDeviceCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateBiometricDeviceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateBiometricDeviceCommand request, CancellationToken cancellationToken)
    {
        var facilityExists = await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId, cancellationToken) is not null;

        if (!facilityExists)
            return Result.Failure<Guid>(Error.Validation("BiometricDevice.InvalidFacility", "The specified facility does not exist."));

        if (request.OrgUnitId is not null)
        {
            var orgUnitExists = await unitOfWork.Repository<OrgUnit>().GetByIdAsync(request.OrgUnitId.Value, cancellationToken) is not null;

            if (!orgUnitExists)
                return Result.Failure<Guid>(Error.Validation("BiometricDevice.InvalidOrgUnit", "The specified org unit does not exist."));
        }

        var repository = unitOfWork.Repository<BiometricDevice>();

        var deviceSerial = request.DeviceSerial.Trim();

        var existing = await repository.FirstOrDefaultAsync(new BiometricDeviceBySerialSpec(deviceSerial), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("BiometricDevice.SerialTaken", $"Device serial '{deviceSerial}' is already in use."));

        var device = BiometricDevice.Create(
            request.FacilityId,
            request.OrgUnitId,
            request.DeviceSerial,
            request.Name,
            request.Type,
            request.VendorName,
            request.IpAddress,
            request.Location);

        await repository.AddAsync(device, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(device.Id);
    }
}
