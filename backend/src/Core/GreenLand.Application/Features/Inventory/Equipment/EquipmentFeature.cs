using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Equipment;

// ---- DTOs --------------------------------------------------------------------------------------

/// <summary>
/// One tracked device as a list or detail screen shows it.
///
/// Deliberately carries no acquisition cost. The money lives on the Billing <c>FixedAsset</c> behind
/// <c>billing:fixed-assets:read</c>, and a biomedical technician needs the machine's record without
/// it. <see cref="FixedAssetId"/> says whether there is a register row to go and look at.
/// </summary>
public sealed record EquipmentUnitDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    string AssetTag,
    string? SerialNumber,
    EquipmentStatus Status,
    Guid? FacilityId,
    Guid? OrgUnitId,
    Guid? RoomId,
    Guid? CustodianUserId,
    DateOnly? WarrantyExpiresOn,
    bool IsWarrantyExpired,
    DateOnly? CommissionedOn,
    DateOnly? DecommissionedOn,
    Guid? SupplierId,
    string? SupplierName,
    Guid? FixedAssetId,
    string? Notes);

/// <summary>One spell of a device being somewhere, in someone's care.</summary>
public sealed record EquipmentAssignmentDto(
    Guid Id,
    Guid EquipmentUnitId,
    Guid? OrgUnitId,
    Guid? RoomId,
    Guid? CustodianUserId,
    DateTimeOffset AssignedAt,
    Guid AssignedByUserId,
    DateTimeOffset? ReleasedAt,
    Guid? ReleasedByUserId,
    string? Reason,
    bool IsOpen);

// ---- Shared projection -------------------------------------------------------------------------

internal static class EquipmentProjection
{
    /// <summary>
    /// One projection so the list and the detail read cannot disagree about what a unit is. Joined
    /// to the catalogue because an asset tag alone does not say what the machine is, and left-joined
    /// to the supplier because plenty of equipment was donated or predates the supplier record.
    /// </summary>
    ///
    /// <param name="units">
    /// The units to project, <b>already filtered</b>. Filtering has to happen before the projection
    /// rather than on the DTO afterwards: Status is stored through a string converter, and asking EF
    /// to filter a converted enum by reading it back off a record constructor over a left join is
    /// not something it can translate -- it gives up with "The LINQ expression could not be
    /// translated" and the endpoint answers 500. It did exactly that for every caller as soon as
    /// there were rows to return.
    /// </param>
    internal static IQueryable<EquipmentUnitDto> Project(
        IApplicationDbContext dbContext, IQueryable<EquipmentUnit> units, DateOnly today) =>
        from u in units
        join i in dbContext.Items.AsNoTracking() on u.ItemId equals i.Id
        join s in dbContext.Suppliers.AsNoTracking() on u.SupplierId equals s.Id into suppliers
        from s in suppliers.DefaultIfEmpty()
        select new EquipmentUnitDto(
            u.Id,
            u.ItemId,
            i.Code,
            i.Name,
            i.ArabicName,
            u.AssetTag,
            u.SerialNumber,
            u.Status,
            u.FacilityId,
            u.OrgUnitId,
            u.RoomId,
            u.CustodianUserId,
            u.WarrantyExpiresOn,
            u.WarrantyExpiresOn != null && u.WarrantyExpiresOn < today,
            u.CommissionedOn,
            u.DecommissionedOn,
            u.SupplierId,
            s != null ? s.Name : null,
            u.FixedAssetId,
            u.Notes);
}

// ---- List --------------------------------------------------------------------------------------

/// <summary>
/// The equipment register, filtered the way the people who use it ask: what is in this ward, what is
/// this person holding, what is out of service, what is about to come off warranty.
/// </summary>
public sealed record ListEquipmentUnitsQuery(
    Guid? ItemId = null,
    Guid? OrgUnitId = null,
    Guid? RoomId = null,
    Guid? CustodianUserId = null,
    EquipmentStatus? Status = null,
    int? WarrantyExpiringWithinDays = null,
    string? Search = null,
    bool IncludeClosed = false)
    : IQuery<Result<IReadOnlyList<EquipmentUnitDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:equipment:read";
}

public sealed class ListEquipmentUnitsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ListEquipmentUnitsQuery, Result<IReadOnlyList<EquipmentUnitDto>>>
{
    public async Task<Result<IReadOnlyList<EquipmentUnitDto>>> Handle(
        ListEquipmentUnitsQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        // Every filter goes on the entity, before the projection -- see the note on Project.
        var query = dbContext.EquipmentUnits.AsNoTracking();

        if (request.ItemId is { } itemId)
            query = query.Where(u => u.ItemId == itemId);

        if (request.OrgUnitId is { } orgUnitId)
            query = query.Where(u => u.OrgUnitId == orgUnitId);

        if (request.RoomId is { } roomId)
            query = query.Where(u => u.RoomId == roomId);

        if (request.CustodianUserId is { } custodianUserId)
            query = query.Where(u => u.CustodianUserId == custodianUserId);

        if (request.Status is { } status)
            query = query.Where(u => u.Status == status);

        // Retired and scrapped units are hidden by default but never deleted -- a maintenance
        // history and a disposal record both keep pointing at them. Lost stays visible on purpose:
        // it is an open question, and hiding it is how a machine stops being looked for.
        if (!request.IncludeClosed && request.Status is null)
        {
            query = query.Where(u =>
                u.Status != EquipmentStatus.Retired && u.Status != EquipmentStatus.Scrapped);
        }

        if (request.WarrantyExpiringWithinDays is { } days)
        {
            var horizon = today.AddDays(days);
            query = query.Where(u => u.WarrantyExpiresOn != null && u.WarrantyExpiresOn <= horizon);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            // Upper-cased rather than ILike: that is an Npgsql extension, and a tag typed in
            // lower case still has to find the machine it is stuck to. The catalogue half is an
            // EXISTS rather than a join so that this stays a filter on the entity.
            var term = request.Search.Trim().ToUpperInvariant();
            query = query.Where(u =>
                u.AssetTag.Contains(term)
                || (u.SerialNumber != null && u.SerialNumber.ToUpper().Contains(term))
                || dbContext.Items.Any(i =>
                    i.Id == u.ItemId
                    && (i.Code.ToUpper().Contains(term) || i.Name.ToUpper().Contains(term))));
        }

        var units = await EquipmentProjection
            .Project(dbContext, query.OrderBy(u => u.AssetTag), today)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<EquipmentUnitDto>>(units);
    }
}

// ---- Get by id, and by tag ---------------------------------------------------------------------

public sealed record GetEquipmentUnitQuery(Guid Id)
    : IQuery<Result<EquipmentUnitDto>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:equipment:read";
}

public sealed class GetEquipmentUnitQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetEquipmentUnitQuery, Result<EquipmentUnitDto>>
{
    public async Task<Result<EquipmentUnitDto>> Handle(
        GetEquipmentUnitQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var unit = await EquipmentProjection
            .Project(dbContext, dbContext.EquipmentUnits.AsNoTracking().Where(u => u.Id == request.Id), today)
            .FirstOrDefaultAsync(cancellationToken);

        return unit is null
            ? Result.Failure<EquipmentUnitDto>(
                Error.NotFound("Equipment.NotFound", "That equipment unit was not found."))
            : Result.Success(unit);
    }
}

/// <summary>
/// What the scanner calls after reading an asset tag. Separate from the id lookup because a tag is
/// what is physically on the machine and an id is not written down anywhere.
/// </summary>
public sealed record GetEquipmentUnitByTagQuery(string AssetTag)
    : IQuery<Result<EquipmentUnitDto>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:equipment:read";
}

public sealed class GetEquipmentUnitByTagQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetEquipmentUnitByTagQuery, Result<EquipmentUnitDto>>
{
    public async Task<Result<EquipmentUnitDto>> Handle(
        GetEquipmentUnitByTagQuery request, CancellationToken cancellationToken)
    {
        // Tags are stored upper-cased, and a tag read off a sticker in lower case must still find
        // the machine it belongs to.
        var tag = (request.AssetTag ?? string.Empty).Trim().ToUpperInvariant();
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var unit = await EquipmentProjection
            .Project(dbContext, dbContext.EquipmentUnits.AsNoTracking().Where(u => u.AssetTag == tag), today)
            .FirstOrDefaultAsync(cancellationToken);

        return unit is null
            ? Result.Failure<EquipmentUnitDto>(
                Error.NotFound("Equipment.TagNotFound", $"No equipment answers to the tag '{tag}'."))
            : Result.Success(unit);
    }
}

// ---- Assignment history ------------------------------------------------------------------------

public sealed record ListEquipmentAssignmentsQuery(Guid EquipmentUnitId)
    : IQuery<Result<IReadOnlyList<EquipmentAssignmentDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:equipment:read";
}

public sealed class ListEquipmentAssignmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListEquipmentAssignmentsQuery, Result<IReadOnlyList<EquipmentAssignmentDto>>>
{
    public async Task<Result<IReadOnlyList<EquipmentAssignmentDto>>> Handle(
        ListEquipmentAssignmentsQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.EquipmentAssignments.AsNoTracking()
            .Where(a => a.EquipmentUnitId == request.EquipmentUnitId)
            .OrderByDescending(a => a.AssignedAt)
            .Select(a => new EquipmentAssignmentDto(
                a.Id, a.EquipmentUnitId, a.OrgUnitId, a.RoomId, a.CustodianUserId,
                a.AssignedAt, a.AssignedByUserId, a.ReleasedAt, a.ReleasedByUserId, a.Reason,
                a.ReleasedAt == null))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<EquipmentAssignmentDto>>(rows);
    }
}

// ---- Register ----------------------------------------------------------------------------------

/// <param name="AssetTag">Null asks for one to be generated. Supplied when the sticker already exists.</param>
/// <remarks>
/// There is deliberately no <c>FacilityId</c> to pass. A device is in whatever facility its
/// department is in, so the facility is read from <paramref name="OrgUnitId"/> rather than accepted
/// from the caller -- otherwise a registration can claim one facility while naming a department in
/// another, and the record contradicts itself. It also means this command has no client-facing
/// facility to scope, which is the question <c>FacilityScopeCoverageTests</c> exists to force an
/// answer to.
/// </remarks>
public sealed record RegisterEquipmentUnitCommand(
    Guid ItemId,
    string? AssetTag = null,
    string? SerialNumber = null,
    Guid? OrgUnitId = null,
    Guid? RoomId = null,
    Guid? CustodianUserId = null,
    DateOnly? WarrantyExpiresOn = null,
    DateOnly? CommissionedOn = null,
    Guid? SupplierId = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:equipment:write";

    public string EntityName => "EquipmentUnit";

    public string? Summary => $"Equipment registered against item {ItemId}";
}

public sealed class RegisterEquipmentUnitCommandValidator : AbstractValidator<RegisterEquipmentUnitCommand>
{
    public RegisterEquipmentUnitCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.AssetTag).MaximumLength(32);
        RuleFor(x => x.SerialNumber).MaximumLength(64);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class RegisterEquipmentUnitCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : IRequestHandler<RegisterEquipmentUnitCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RegisterEquipmentUnitCommand request, CancellationToken cancellationToken)
    {
        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == request.ItemId)
            .Select(i => new { i.Id, i.Type, i.IsActive })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
            return Result.Failure<Guid>(Error.Validation("Equipment.InvalidItem", "That catalogue item does not exist."));

        // Tracking a box of gloves individually is a data-entry mistake, not a feature: a
        // consumable's identity is its lot, and one row per glove would make both lists useless.
        if (item.Type is not (ItemType.DeviceAsset or ItemType.SparePart))
            return Result.Failure<Guid>(Error.Validation(
                "Equipment.NotADevice",
                "Only a device-asset or spare-part item can be tracked as equipment. Consumables are "
                + "counted as stock, not tracked as individual units."));

        var tag = string.IsNullOrWhiteSpace(request.AssetTag)
            ? await NextAssetTagAsync(dbContext, cancellationToken)
            : request.AssetTag.Trim().ToUpperInvariant();

        if (await dbContext.EquipmentUnits.AsNoTracking().AnyAsync(u => u.AssetTag == tag, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("Equipment.TagTaken", $"The asset tag '{tag}' is already in use."));

        if (!string.IsNullOrWhiteSpace(request.SerialNumber))
        {
            var serial = request.SerialNumber.Trim();

            if (await dbContext.EquipmentUnits.AsNoTracking()
                    .AnyAsync(u => u.ItemId == request.ItemId && u.SerialNumber == serial, cancellationToken))
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "Equipment.SerialTaken", $"Serial '{serial}' is already registered against this model."));
            }
        }

        if (request.SupplierId is { } supplierId
            && !await dbContext.Suppliers.AsNoTracking().AnyAsync(s => s.Id == supplierId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("Equipment.InvalidSupplier", "That supplier does not exist."));
        }

        var placement = await EquipmentPlacement.ResolveAsync(dbContext, request.OrgUnitId, cancellationToken);

        if (placement.IsFailure)
            return Result.Failure<Guid>(placement.FirstError);

        EquipmentUnit unit;

        try
        {
            unit = EquipmentUnit.Create(
                request.ItemId, tag, request.SerialNumber, placement.Value, request.OrgUnitId,
                request.RoomId, request.CustodianUserId, request.WarrantyExpiresOn,
                request.CommissionedOn, request.SupplierId, notes: request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Equipment.Invalid", ex.Message));
        }

        await unitOfWork.Repository<EquipmentUnit>().AddAsync(unit, cancellationToken);

        // Registered somewhere is registered to someone: opening the first assignment here means the
        // history starts at the beginning rather than at the first transfer.
        if (request.OrgUnitId is not null || request.RoomId is not null || request.CustodianUserId is not null)
        {
            var assignment = EquipmentAssignment.Open(
                unit.Id, currentUserService.UserId ?? Guid.Empty, dateTimeProvider.UtcNow,
                request.OrgUnitId, request.RoomId, request.CustodianUserId, "Registered");

            await unitOfWork.Repository<EquipmentAssignment>().AddAsync(assignment, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(unit.Id);
    }

    /// <summary>
    /// The next tag in the <c>EQ-00000</c> series.
    /// </summary>
    /// <remarks>
    /// Counting the existing rows would reuse a tag as soon as one unit is deleted, and tags must
    /// never be reused -- the old sticker is still on a machine somewhere. So this reads the highest
    /// number issued rather than how many exist. It is not a numbering sequence: Billing's is
    /// fiscal-year scoped, which is wrong for a permanent identifier, and HR's lives in HR. A proper
    /// Inventory sequence mirroring HR's shape is the follow-up, at which point this goes away.
    /// </remarks>
    private static async Task<string> NextAssetTagAsync(IApplicationDbContext dbContext, CancellationToken ct)
    {
        var tags = await dbContext.EquipmentUnits.AsNoTracking()
            .Where(u => u.AssetTag.StartsWith("EQ-"))
            .Select(u => u.AssetTag)
            .ToListAsync(ct);

        var highest = tags
            .Select(t => int.TryParse(t.AsSpan(3), out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"EQ-{highest + 1:D5}";
    }
}

/// <summary>
/// The facility a placement implies, and the check that the department exists at all.
///
/// Shared by register and assign so a move cannot leave the facility behind: a machine sent to
/// another site's ward has changed facility, and a stale value there would quietly mis-scope every
/// list and every warranty sweep that filters on it.
/// </summary>
internal static class EquipmentPlacement
{
    internal static async Task<Result<Guid?>> ResolveAsync(
        IApplicationDbContext dbContext, Guid? orgUnitId, CancellationToken cancellationToken)
    {
        if (orgUnitId is not { } id)
            return Result.Success<Guid?>(null);

        var orgUnit = await dbContext.OrgUnits.AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new { o.FacilityId, o.IsActive })
            .FirstOrDefaultAsync(cancellationToken);

        if (orgUnit is null)
            return Result.Failure<Guid?>(
                Error.Validation("Equipment.InvalidOrgUnit", "That department or ward does not exist."));

        // Deactivated deliberately allowed: a ward can close while equipment is still physically in
        // it, and refusing the placement would leave the machine recorded nowhere.
        return Result.Success<Guid?>(orgUnit.FacilityId);
    }
}

// ---- Update ------------------------------------------------------------------------------------

public sealed record UpdateEquipmentUnitCommand(
    Guid Id,
    string? SerialNumber,
    DateOnly? WarrantyExpiresOn,
    DateOnly? CommissionedOn,
    Guid? SupplierId,
    string? Notes) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:equipment:write";

    public string EntityName => "EquipmentUnit";

    public string? EntityId => Id.ToString();
}

public sealed class UpdateEquipmentUnitCommandValidator : AbstractValidator<UpdateEquipmentUnitCommand>
{
    public UpdateEquipmentUnitCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.SerialNumber).MaximumLength(64);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class UpdateEquipmentUnitCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateEquipmentUnitCommand, Result>
{
    public async Task<Result> Handle(UpdateEquipmentUnitCommand request, CancellationToken cancellationToken)
    {
        var repo = unitOfWork.Repository<EquipmentUnit>();
        var unit = await repo.GetByIdAsync(request.Id, cancellationToken);

        if (unit is null)
            return Result.Failure(Error.NotFound("Equipment.NotFound", "That equipment unit was not found."));

        if (!string.IsNullOrWhiteSpace(request.SerialNumber))
        {
            var serial = request.SerialNumber.Trim();

            if (await dbContext.EquipmentUnits.AsNoTracking()
                    .AnyAsync(u => u.ItemId == unit.ItemId && u.SerialNumber == serial && u.Id != unit.Id,
                        cancellationToken))
            {
                return Result.Failure(Error.Conflict(
                    "Equipment.SerialTaken", $"Serial '{serial}' is already registered against this model."));
            }
        }

        if (request.SupplierId is { } supplierId
            && !await dbContext.Suppliers.AsNoTracking().AnyAsync(s => s.Id == supplierId, cancellationToken))
        {
            return Result.Failure(Error.Validation("Equipment.InvalidSupplier", "That supplier does not exist."));
        }

        unit.Update(
            request.SerialNumber, request.WarrantyExpiresOn, request.CommissionedOn,
            request.SupplierId, request.Notes);

        repo.Update(unit);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Change status -----------------------------------------------------------------------------

public sealed record ChangeEquipmentStatusCommand(Guid Id, EquipmentStatus Status, string? Reason = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:equipment:write";

    public string EntityName => "EquipmentUnit";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Equipment status set to {Status}";
}

public sealed class ChangeEquipmentStatusCommandValidator : AbstractValidator<ChangeEquipmentStatusCommand>
{
    public ChangeEquipmentStatusCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(200);
    }
}

public sealed class ChangeEquipmentStatusCommandHandler(
    IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ChangeEquipmentStatusCommand, Result>
{
    public async Task<Result> Handle(ChangeEquipmentStatusCommand request, CancellationToken cancellationToken)
    {
        var repo = unitOfWork.Repository<EquipmentUnit>();
        var unit = await repo.GetByIdAsync(request.Id, cancellationToken);

        if (unit is null)
            return Result.Failure(Error.NotFound("Equipment.NotFound", "That equipment unit was not found."));

        try
        {
            unit.ChangeStatus(request.Status, DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return Result.Failure(Error.Validation("Equipment.InvalidStatus", ex.Message));
        }

        repo.Update(unit);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Assign and release ------------------------------------------------------------------------

/// <summary>
/// Moves a device: closes whatever assignment is open and opens a new one, in one transaction. The
/// transfer <i>is</i> that pair, which is why there is no update command for an assignment.
/// </summary>
public sealed record AssignEquipmentUnitCommand(
    Guid Id,
    Guid? OrgUnitId = null,
    Guid? RoomId = null,
    Guid? CustodianUserId = null,
    string? Reason = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:equipment:transfer";

    public string EntityName => "EquipmentUnit";

    public string? EntityId => Id.ToString();

    public string? Summary => "Equipment assigned";
}

public sealed class AssignEquipmentUnitCommandValidator : AbstractValidator<AssignEquipmentUnitCommand>
{
    public AssignEquipmentUnitCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(200);

        RuleFor(x => x)
            .Must(x => x.OrgUnitId is not null || x.RoomId is not null || x.CustodianUserId is not null)
            .WithMessage("An assignment needs at least one of a department, a room or a custodian.");
    }
}

public sealed class AssignEquipmentUnitCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : IRequestHandler<AssignEquipmentUnitCommand, Result>
{
    public async Task<Result> Handle(AssignEquipmentUnitCommand request, CancellationToken cancellationToken)
    {
        var repo = unitOfWork.Repository<EquipmentUnit>();
        var unit = await repo.GetByIdAsync(request.Id, cancellationToken);

        if (unit is null)
            return Result.Failure(Error.NotFound("Equipment.NotFound", "That equipment unit was not found."));

        if (unit.IsClosed)
            return Result.Failure(Error.Validation(
                "Equipment.Closed", $"A {unit.Status} unit cannot be assigned. Return it to service first."));

        var userId = currentUserService.UserId ?? Guid.Empty;

        if (userId == Guid.Empty)
            return Result.Failure(Error.Validation("Equipment.NoActor", "The current user could not be resolved."));

        var placement = await EquipmentPlacement.ResolveAsync(dbContext, request.OrgUnitId, cancellationToken);

        if (placement.IsFailure)
            return Result.Failure(placement.FirstError);

        var now = dateTimeProvider.UtcNow;
        var assignmentRepo = unitOfWork.Repository<EquipmentAssignment>();

        var open = await dbContext.EquipmentAssignments
            .Where(a => a.EquipmentUnitId == unit.Id && a.ReleasedAt == null)
            .ToListAsync(cancellationToken);

        // Plural on purpose. The filtered unique index makes more than one impossible going forward,
        // but closing every open row is cheap and leaves no way for an older stray to block the
        // insert below.
        foreach (var previous in open)
        {
            previous.Release(userId, now, request.Reason);
            assignmentRepo.Update(previous);
        }

        EquipmentAssignment assignment;

        try
        {
            assignment = EquipmentAssignment.Open(
                unit.Id, userId, now, request.OrgUnitId, request.RoomId, request.CustodianUserId, request.Reason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Equipment.InvalidAssignment", ex.Message));
        }

        await assignmentRepo.AddAsync(assignment, cancellationToken);

        unit.PlaceAt(placement.Value, request.OrgUnitId, request.RoomId, request.CustodianUserId);
        repo.Update(unit);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

/// <summary>Hands a device back: closes the open assignment and leaves it assigned to nobody.</summary>
public sealed record ReleaseEquipmentUnitCommand(Guid Id, string? Reason = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:equipment:transfer";

    public string EntityName => "EquipmentUnit";

    public string? EntityId => Id.ToString();

    public string? Summary => "Equipment released";
}

public sealed class ReleaseEquipmentUnitCommandValidator : AbstractValidator<ReleaseEquipmentUnitCommand>
{
    public ReleaseEquipmentUnitCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(200);
    }
}

public sealed class ReleaseEquipmentUnitCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : IRequestHandler<ReleaseEquipmentUnitCommand, Result>
{
    public async Task<Result> Handle(ReleaseEquipmentUnitCommand request, CancellationToken cancellationToken)
    {
        var repo = unitOfWork.Repository<EquipmentUnit>();
        var unit = await repo.GetByIdAsync(request.Id, cancellationToken);

        if (unit is null)
            return Result.Failure(Error.NotFound("Equipment.NotFound", "That equipment unit was not found."));

        var userId = currentUserService.UserId ?? Guid.Empty;

        if (userId == Guid.Empty)
            return Result.Failure(Error.Validation("Equipment.NoActor", "The current user could not be resolved."));

        var now = dateTimeProvider.UtcNow;
        var assignmentRepo = unitOfWork.Repository<EquipmentAssignment>();

        var open = await dbContext.EquipmentAssignments
            .Where(a => a.EquipmentUnitId == unit.Id && a.ReleasedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var previous in open)
        {
            previous.Release(userId, now, request.Reason);
            assignmentRepo.Update(previous);
        }

        unit.PlaceAt(null, null, null, null);
        repo.Update(unit);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Capitalise --------------------------------------------------------------------------------

/// <summary>
/// Links a tracked unit to the Billing register row it is capitalised as.
/// </summary>
/// <remarks>
/// Linking only. It posts nothing, because creating a <c>FixedAsset</c> posts nothing either -- the
/// acquisition is assumed already recorded by whatever paid for it. Which document that was decides
/// whether the cost is already on the asset account or still sitting in inventory, and that is the
/// conversion workflow's problem, not this command's. Use this when the register row already exists.
/// </remarks>
public sealed record CapitaliseEquipmentUnitCommand(Guid Id, Guid FixedAssetId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:equipment:write";

    public string EntityName => "EquipmentUnit";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Equipment linked to fixed asset {FixedAssetId}";
}

public sealed class CapitaliseEquipmentUnitCommandValidator : AbstractValidator<CapitaliseEquipmentUnitCommand>
{
    public CapitaliseEquipmentUnitCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FixedAssetId).NotEmpty();
    }
}

public sealed class CapitaliseEquipmentUnitCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CapitaliseEquipmentUnitCommand, Result>
{
    public async Task<Result> Handle(CapitaliseEquipmentUnitCommand request, CancellationToken cancellationToken)
    {
        var repo = unitOfWork.Repository<EquipmentUnit>();
        var unit = await repo.GetByIdAsync(request.Id, cancellationToken);

        if (unit is null)
            return Result.Failure(Error.NotFound("Equipment.NotFound", "That equipment unit was not found."));

        // One register row, one machine. Without this an asset could be depreciated twice over.
        var alreadyLinked = await dbContext.EquipmentUnits.AsNoTracking()
            .AnyAsync(u => u.FixedAssetId == request.FixedAssetId && u.Id != unit.Id, cancellationToken);

        if (alreadyLinked)
            return Result.Failure(Error.Conflict(
                "Equipment.FixedAssetTaken",
                "Another unit is already capitalised as that fixed asset. Two machines sharing one "
                + "register row would be depreciated once between them."));

        try
        {
            unit.Capitalise(request.FixedAssetId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Equipment.InvalidFixedAsset", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Equipment.AlreadyCapitalised", ex.Message));
        }

        repo.Update(unit);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
