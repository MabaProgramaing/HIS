using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.PatientDevices.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.PatientDevices.Queries;

public sealed class ListDevicesForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDevicesForPatientQuery, Result<IReadOnlyList<PatientDeviceDto>>>
{
    public async Task<Result<IReadOnlyList<PatientDeviceDto>>> Handle(ListDevicesForPatientQuery request, CancellationToken cancellationToken)
    {
        var devices = await dbContext.PatientDevices.AsNoTracking()
            .Where(d => d.PatientId == request.PatientId)
            .OrderByDescending(d => d.ImplantedOn)
            .Select(d => new PatientDeviceDto(
                d.Id, d.PatientId, d.DeviceTypeItemId, d.DeviceTypeName, d.Manufacturer, d.Model, d.SerialNumber,
                d.LotNumber, d.ImplantedOn, d.ImplantLocation, d.AnatomicalStructureId, d.SurgeonId,
                d.RemovedOn, d.RemovalReason, d.Notes))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PatientDeviceDto>>(devices);
    }
}
