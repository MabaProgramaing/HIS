using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.BiometricDevices.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Queries.ListBiometricDevices;

public sealed class ListBiometricDevicesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBiometricDevicesQuery, Result<IReadOnlyList<BiometricDeviceDto>>>
{
    public async Task<Result<IReadOnlyList<BiometricDeviceDto>>> Handle(ListBiometricDevicesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.BiometricDevices.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(d => d.FacilityId == request.FacilityId);

        if (!request.IncludeInactive)
            query = query.Where(d => d.IsActive);

        var devices = await (
            from d in query
            join f in dbContext.Facilities.AsNoTracking() on d.FacilityId equals f.Id
            join u in dbContext.OrgUnits.AsNoTracking() on d.OrgUnitId equals u.Id into orgUnits
            from u in orgUnits.DefaultIfEmpty()
            orderby d.Name
            select new BiometricDeviceDto(
                d.Id, d.FacilityId, f.Name, d.OrgUnitId, u == null ? null : u.Name,
                d.DeviceSerial, d.Name, d.Type.ToString(), d.VendorName, d.IpAddress, d.Location, d.IsActive, d.LastSyncAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<BiometricDeviceDto>>(devices);
    }
}
