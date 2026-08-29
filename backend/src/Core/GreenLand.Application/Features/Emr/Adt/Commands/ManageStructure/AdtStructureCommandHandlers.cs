using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Adt.Commands.ManageStructure;

public sealed class CreateWardCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateWardCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWardCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var exists = await dbContext.Wards.AsNoTracking().AnyAsync(w => w.Code == code, cancellationToken);

        if (exists)
            return Result.Failure<Guid>(Error.Conflict("Ward.DuplicateCode", $"A ward with code '{code}' already exists."));

        var ward = Ward.Create(request.Code, request.NameEn, request.NameAr, request.CareLevel);
        await unitOfWork.Repository<Ward>().AddAsync(ward, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(ward.Id);
    }
}

public sealed class CreateRoomCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateRoomCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRoomCommand request, CancellationToken cancellationToken)
    {
        var wardExists = await dbContext.Wards.AsNoTracking().AnyAsync(w => w.Id == request.WardId && w.IsActive, cancellationToken);

        if (!wardExists)
            return Result.Failure<Guid>(Error.Validation("Room.InvalidWard", "The specified ward does not exist or is inactive."));

        var code = request.Code.Trim().ToUpperInvariant();
        var exists = await dbContext.Rooms.AsNoTracking().AnyAsync(r => r.WardId == request.WardId && r.Code == code, cancellationToken);

        if (exists)
            return Result.Failure<Guid>(Error.Conflict("Room.DuplicateCode", $"Room '{code}' already exists in this ward."));

        var room = Room.Create(request.WardId, request.Code, request.NameEn);
        await unitOfWork.Repository<Room>().AddAsync(room, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(room.Id);
    }
}

public sealed class CreateBedCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateBedCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateBedCommand request, CancellationToken cancellationToken)
    {
        var roomExists = await dbContext.Rooms.AsNoTracking().AnyAsync(r => r.Id == request.RoomId && r.IsActive, cancellationToken);

        if (!roomExists)
            return Result.Failure<Guid>(Error.Validation("Bed.InvalidRoom", "The specified room does not exist or is inactive."));

        var code = request.Code.Trim().ToUpperInvariant();
        var exists = await dbContext.Beds.AsNoTracking().AnyAsync(b => b.RoomId == request.RoomId && b.Code == code, cancellationToken);

        if (exists)
            return Result.Failure<Guid>(Error.Conflict("Bed.DuplicateCode", $"Bed '{code}' already exists in this room."));

        var bed = Bed.Create(request.RoomId, request.Code);
        await unitOfWork.Repository<Bed>().AddAsync(bed, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(bed.Id);
    }
}

public sealed class SetBedServiceStateCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetBedServiceStateCommand, Result>
{
    public async Task<Result> Handle(SetBedServiceStateCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Bed>();
        var bed = await repository.GetByIdAsync(request.BedId, cancellationToken);

        if (bed is null)
            return Result.Failure(Error.NotFound("Bed.NotFound", $"Bed '{request.BedId}' was not found."));

        try
        {
            if (request.InService)
                bed.ReturnToService();
            else
                bed.MarkOutOfService();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Bed.InvalidState", ex.Message));
        }

        repository.Update(bed);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
