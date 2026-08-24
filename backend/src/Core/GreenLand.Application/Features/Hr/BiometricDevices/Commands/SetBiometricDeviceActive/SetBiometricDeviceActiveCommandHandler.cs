using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Commands.SetBiometricDeviceActive;

public sealed class SetBiometricDeviceActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetBiometricDeviceActiveCommand, Result>
{
    public async Task<Result> Handle(SetBiometricDeviceActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BiometricDevice>();

        var device = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (device is null)
            return Result.Failure(Error.NotFound("BiometricDevice.NotFound", $"Biometric device '{request.Id}' was not found."));

        if (request.IsActive)
            device.Activate();
        else
            device.Deactivate();

        repository.Update(device);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
