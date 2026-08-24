using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BiometricDevices.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Queries.GetBiometricDeviceById;

public sealed class GetBiometricDeviceByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetBiometricDeviceByIdQuery, Result<BiometricDeviceDto>>
{
    public async Task<Result<BiometricDeviceDto>> Handle(GetBiometricDeviceByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from d in dbContext.BiometricDevices.AsNoTracking()
            where d.Id == request.Id
            join f in dbContext.Facilities.AsNoTracking() on d.FacilityId equals f.Id
            join u in dbContext.OrgUnits.AsNoTracking() on d.OrgUnitId equals u.Id into orgUnits
            from u in orgUnits.DefaultIfEmpty()
            select new BiometricDeviceDto(
                d.Id, d.FacilityId, f.Name, d.OrgUnitId, u == null ? null : u.Name,
                d.DeviceSerial, d.Name, d.Type.ToString(), d.VendorName, d.IpAddress, d.Location, d.IsActive, d.LastSyncAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<BiometricDeviceDto>(Error.NotFound("BiometricDevice.NotFound", $"Biometric device '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
