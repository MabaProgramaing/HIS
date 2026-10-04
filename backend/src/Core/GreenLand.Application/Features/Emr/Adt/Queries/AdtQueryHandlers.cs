using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Adt.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Adt.Queries;

public sealed class ListWardsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWardsQuery, Result<IReadOnlyList<WardDto>>>
{
    public async Task<Result<IReadOnlyList<WardDto>>> Handle(ListWardsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Wards.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(w => w.IsActive);

        var wards = await query.OrderBy(w => w.Code)
            .Select(w => new WardDto(w.Id, w.Code, w.NameEn, w.NameAr, w.IsActive, w.CareLevel.ToString()))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<WardDto>>(wards);
    }
}

public sealed class ListRoomsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRoomsQuery, Result<IReadOnlyList<RoomDto>>>
{
    public async Task<Result<IReadOnlyList<RoomDto>>> Handle(ListRoomsQuery request, CancellationToken cancellationToken)
    {
        var rooms = await dbContext.Rooms.AsNoTracking()
            .Where(r => r.WardId == request.WardId)
            .OrderBy(r => r.Code)
            .Select(r => new RoomDto(r.Id, r.WardId, r.Code, r.NameEn, r.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<RoomDto>>(rooms);
    }
}

public sealed class ListBedsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBedsQuery, Result<IReadOnlyList<BedDto>>>
{
    public async Task<Result<IReadOnlyList<BedDto>>> Handle(ListBedsQuery request, CancellationToken cancellationToken)
    {
        var beds = await dbContext.Beds.AsNoTracking()
            .Where(b => b.RoomId == request.RoomId)
            .OrderBy(b => b.Code)
            .Select(b => new BedDto(b.Id, b.RoomId, b.Code, b.Status.ToString(), b.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<BedDto>>(beds);
    }
}

public sealed class ListAvailableBedsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAvailableBedsQuery, Result<IReadOnlyList<AvailableBedDto>>>
{
    public async Task<Result<IReadOnlyList<AvailableBedDto>>> Handle(ListAvailableBedsQuery request, CancellationToken cancellationToken)
    {
        // Filter before the constructor projection and order after materializing: EF cannot bind
        // Where/OrderBy back through positional constructor arguments of the DTO.
        var beds = await (
            from bed in dbContext.Beds.AsNoTracking()
            join room in dbContext.Rooms.AsNoTracking() on bed.RoomId equals room.Id
            join ward in dbContext.Wards.AsNoTracking() on room.WardId equals ward.Id
            where bed.Status == BedStatus.Available && bed.IsActive && room.IsActive && ward.IsActive
                && (request.WardId == null || ward.Id == request.WardId)
            select new AvailableBedDto(bed.Id, bed.Code, room.Id, room.Code, ward.Id, ward.Code, ward.NameEn, ward.NameAr))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AvailableBedDto>>(
            beds.OrderBy(b => b.WardCode).ThenBy(b => b.RoomCode).ThenBy(b => b.BedCode).ToList());
    }
}

public sealed class ListAdmissionsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAdmissionsForPatientQuery, Result<IReadOnlyList<AdmissionDto>>>
{
    public async Task<Result<IReadOnlyList<AdmissionDto>>> Handle(ListAdmissionsForPatientQuery request, CancellationToken cancellationToken)
    {
        var admissions = await AdtProjection.Project(dbContext, dbContext.Admissions.AsNoTracking()
                .Where(a => a.PatientId == request.PatientId))
            .ToListAsync(cancellationToken);

        // Ordered in memory: DateTimeOffset ORDER BY is not translatable on the SQLite test provider.
        return Result.Success<IReadOnlyList<AdmissionDto>>(
            admissions.OrderByDescending(a => a.AdmittedAt).ToList());
    }
}

public sealed class ListActiveAdmissionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListActiveAdmissionsQuery, Result<IReadOnlyList<AdmissionDto>>>
{
    public async Task<Result<IReadOnlyList<AdmissionDto>>> Handle(ListActiveAdmissionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Admissions.AsNoTracking().Where(a => a.Status == AdmissionStatus.Active);

        if (request.WardId is not null)
            query = query.Where(a => a.WardId == request.WardId);

        var admissions = await AdtProjection.Project(dbContext, query).ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AdmissionDto>>(
            admissions.OrderByDescending(a => a.AdmittedAt).ToList());
    }
}

public sealed class ListTransfersForAdmissionQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListTransfersForAdmissionQuery, Result<IReadOnlyList<AdmissionTransferDto>>>
{
    public async Task<Result<IReadOnlyList<AdmissionTransferDto>>> Handle(ListTransfersForAdmissionQuery request, CancellationToken cancellationToken)
    {
        var transfers = await dbContext.AdmissionTransfers.AsNoTracking()
            .Where(t => t.AdmissionId == request.AdmissionId)
            .OrderBy(t => t.Id)
            .Select(t => new AdmissionTransferDto(
                t.Id, t.AdmissionId, t.TransferType.ToString(), t.FromWardId, t.FromRoomId, t.FromBedId,
                t.ToWardId, t.ToRoomId, t.ToBedId, t.FromProviderId, t.ToProviderId,
                t.ReasonItemId, t.Reason, t.TransferredBy, t.TransferredAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AdmissionTransferDto>>(transfers);
    }
}

internal static class AdtProjection
{
    /// <summary>Shared admission projection joining the current ward/room/bed display names.</summary>
    public static IQueryable<AdmissionDto> Project(IApplicationDbContext dbContext, IQueryable<Admission> query)
        => from a in query
           join ward in dbContext.Wards.AsNoTracking() on a.WardId equals ward.Id
           join room in dbContext.Rooms.AsNoTracking() on a.RoomId equals room.Id
           join bed in dbContext.Beds.AsNoTracking() on a.BedId equals bed.Id
           select new AdmissionDto(
               a.Id, a.PatientId, a.EncounterId, a.AdmissionType.ToString(), a.Source.ToString(),
               a.AdmittingProviderId, a.ResponsibleProviderId, a.AdmittingDiagnosisId, a.AdmittingDiagnosisText,
               a.WardId, a.RoomId, a.BedId, ward.NameEn, room.Code, bed.Code,
               a.AdmittedAt, a.Status.ToString(), a.PlannedDischargeAt, a.DischargedAt,
               a.DischargeDisposition == null ? null : a.DischargeDisposition.ToString(),
               a.CancellationReason);
}
