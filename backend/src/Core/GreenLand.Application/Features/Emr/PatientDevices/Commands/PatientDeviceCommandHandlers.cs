using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.PatientDevices.Commands;

public sealed class RecordPatientDeviceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordPatientDeviceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordPatientDeviceCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        // Structured device type (policy §16).
        var deviceTypeName = request.DeviceTypeName;
        if (request.DeviceTypeItemId is { } deviceTypeItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, deviceTypeItemId, "device-type", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            deviceTypeName = resolved.Value;
        }

        if (string.IsNullOrWhiteSpace(deviceTypeName))
            return Result.Failure<Guid>(Error.Validation("PatientDevice.TypeRequired", "Either a device-type reference or a device type is required."));

        var device = PatientDevice.Create(
            request.PatientId,
            deviceTypeName,
            request.ImplantedOn,
            request.DeviceTypeItemId,
            request.Manufacturer,
            request.Model,
            request.SerialNumber,
            request.LotNumber,
            request.ImplantLocation,
            request.AnatomicalStructureId,
            request.SurgeonId,
            request.Notes);

        await unitOfWork.Repository<PatientDevice>().AddAsync(device, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(device.Id);
    }
}

public sealed class RecordDeviceRemovalCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RecordDeviceRemovalCommand, Result>
{
    public async Task<Result> Handle(RecordDeviceRemovalCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PatientDevice>();
        var device = await repository.GetByIdAsync(request.DeviceId, cancellationToken);

        if (device is null)
            return Result.Failure(Error.NotFound("PatientDevice.NotFound", $"Device '{request.DeviceId}' was not found."));

        try
        {
            device.RecordRemoval(request.RemovedOn, request.Reason);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("PatientDevice.InvalidState", ex.Message));
        }

        repository.Update(device);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
