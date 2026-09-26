using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Compounding;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record CompoundingOrderDto(
    Guid Id,
    string Number,
    Guid CompoundingFormulaVersionId,
    Guid CompoundingFormulaId,
    string FormulaCode,
    string FormulaName,
    CompoundingType CompoundingType,
    int FormulaVersion,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    Guid? PatientId,
    string? PatientName,
    string? PatientMrn,
    Guid? EncounterId,
    Guid? PharmacyOrderId,
    decimal RequestedQuantity,
    CompoundingOrderStatus Status,
    Guid RequestedByUserId,
    string RequestedByName,
    DateTimeOffset RequestedAt,
    DateTimeOffset? RequiredBy,
    bool IsOverdue,
    NutritionAccessRoute? NutritionAccessRoute,
    string? Notes);

public sealed record IngredientUseDto(
    Guid Id,
    Guid MedicationConceptId,
    string MedicationName,
    Guid MedicationProductId,
    string ProductBrandName,
    decimal Quantity,
    decimal? PlannedQuantity,
    decimal? QuantityDeviation,
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    Guid? InventoryTransactionId);

public sealed record CompoundedPreparationDto(
    Guid Id,
    string BatchNumber,
    Guid CompoundingOrderId,
    string CompoundingOrderNumber,
    Guid CompoundingFormulaVersionId,
    string FormulaName,
    int FormulaVersion,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    Guid? PatientId,
    string? PatientName,
    PreparationStatus Status,
    Guid PreparedByUserId,
    string PreparedByName,
    DateTimeOffset PreparedAt,
    decimal ActualYield,
    decimal ExpectedYield,
    decimal YieldVariance,
    bool IsYieldWithinTolerance,
    Guid? CheckedByUserId,
    string? CheckedByName,
    DateTimeOffset? CheckedAt,
    DateTimeOffset? BeyondUseDate,
    bool IsDispensable,
    string? WorkAreaReference,
    Guid? CleanRoomWorkAreaId,
    Guid? RejectionReasonItemId,
    string? RejectionReasonName,
    string? RejectionNotes,
    string? Notes,
    IReadOnlyList<IngredientUseDto> Ingredients);

// ---- Compounding queue -----------------------------------------------------------------------

public sealed record ListCompoundingOrdersQuery(
    Guid? PharmacyLocationId = null,
    CompoundingOrderStatus? Status = null,
    Guid? PatientId = null,
    bool OpenOnly = false,
    int Limit = 100) : IQuery<Result<IReadOnlyList<CompoundingOrderDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

public sealed record GetCompoundingOrderQuery(Guid Id)
    : IQuery<Result<CompoundingOrderDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

internal static class CompoundingOrderReader
{
    internal static async Task<List<CompoundingOrderDto>> BuildAsync(
        IApplicationDbContext dbContext,
        IQueryable<CompoundingOrder> query,
        DateTimeOffset asOf,
        CancellationToken cancellationToken)
    {
        var orders = await query.ToListAsync(cancellationToken);

        if (orders.Count == 0)
            return [];

        var versionIds = orders.Select(o => o.CompoundingFormulaVersionId).Distinct().ToList();
        var versions = await dbContext.CompoundingFormulaVersions.AsNoTracking()
            .Where(v => versionIds.Contains(v.Id))
            .Join(dbContext.CompoundingFormulas.AsNoTracking(), v => v.CompoundingFormulaId, f => f.Id,
                (v, f) => new { v.Id, v.Version, v.CompoundingFormulaId, f.Code, f.NameEn, f.CompoundingType })
            .ToDictionaryAsync(v => v.Id, cancellationToken);

        var locationIds = orders.Select(o => o.PharmacyLocationId).Distinct().ToList();
        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var patientIds = orders.Where(o => o.PatientId is not null).Select(o => o.PatientId!.Value).Distinct().ToList();
        var patients = patientIds.Count == 0
            ? []
            : await dbContext.Patients.AsNoTracking()
                .Where(p => patientIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Mrn, p.Name.FirstName, p.Name.LastName })
                .ToDictionaryAsync(p => p.Id, p => new { p.Mrn, Name = $"{p.FirstName} {p.LastName}" }, cancellationToken);

        var userIds = orders.Select(o => o.RequestedByUserId).Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}", cancellationToken);

        return orders.Select(o =>
        {
            var version = versions.GetValueOrDefault(o.CompoundingFormulaVersionId);
            var patient = o.PatientId is { } pid ? patients.GetValueOrDefault(pid) : null;

            return new CompoundingOrderDto(
                o.Id,
                o.Number,
                o.CompoundingFormulaVersionId,
                version?.CompoundingFormulaId ?? Guid.Empty,
                version?.Code ?? string.Empty,
                version?.NameEn ?? string.Empty,
                version?.CompoundingType ?? CompoundingType.NonSterile,
                version?.Version ?? 0,
                o.PharmacyLocationId,
                locations.GetValueOrDefault(o.PharmacyLocationId, string.Empty),
                o.PatientId,
                patient?.Name,
                patient?.Mrn,
                o.EncounterId,
                o.PharmacyOrderId,
                o.RequestedQuantity,
                o.Status,
                o.RequestedByUserId,
                users.GetValueOrDefault(o.RequestedByUserId, string.Empty),
                o.RequestedAt,
                o.RequiredBy,
                o.RequiredBy is { } due
                    && due < asOf
                    && o.Status is CompoundingOrderStatus.Requested or CompoundingOrderStatus.InPreparation,
                o.NutritionAccessRoute,
                o.Notes);
        }).ToList();
    }
}

public sealed class ListCompoundingOrdersQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<ListCompoundingOrdersQuery, Result<IReadOnlyList<CompoundingOrderDto>>>
{
    public async Task<Result<IReadOnlyList<CompoundingOrderDto>>> Handle(
        ListCompoundingOrdersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CompoundingOrders.AsNoTracking();

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(o => o.PharmacyLocationId == locationId);

        if (request.Status is { } status)
            query = query.Where(o => o.Status == status);

        if (request.PatientId is { } patientId)
            query = query.Where(o => o.PatientId == patientId);

        if (request.OpenOnly)
        {
            query = query.Where(o => o.Status == CompoundingOrderStatus.Requested
                                     || o.Status == CompoundingOrderStatus.InPreparation);
        }

        var rows = await CompoundingOrderReader.BuildAsync(
            dbContext, query.Take(Math.Clamp(request.Limit, 1, 500)), clock.UtcNow, cancellationToken);

        // Due-first, then oldest request. Sorted after materializing: SQLite cannot ORDER BY a
        // DateTimeOffset.
        var sorted = rows
            .OrderBy(o => o.RequiredBy ?? DateTimeOffset.MaxValue)
            .ThenBy(o => o.RequestedAt)
            .ToList();

        return Result.Success<IReadOnlyList<CompoundingOrderDto>>(sorted);
    }
}

public sealed class GetCompoundingOrderQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetCompoundingOrderQuery, Result<CompoundingOrderDto>>
{
    public async Task<Result<CompoundingOrderDto>> Handle(
        GetCompoundingOrderQuery request, CancellationToken cancellationToken)
    {
        var rows = await CompoundingOrderReader.BuildAsync(
            dbContext,
            dbContext.CompoundingOrders.AsNoTracking().Where(o => o.Id == request.Id),
            clock.UtcNow,
            cancellationToken);

        return rows.Count == 0
            ? Result.Failure<CompoundingOrderDto>(Error.NotFound("CompoundingOrder.NotFound", "The requested compounding order does not exist."))
            : Result.Success(rows[0]);
    }
}

// ---- Requesting a preparation ------------------------------------------------------------------

public sealed record CreateCompoundingOrderCommand(
    Guid CompoundingFormulaVersionId,
    Guid PharmacyLocationId,
    decimal RequestedQuantity,
    Guid? PatientId = null,
    Guid? EncounterId = null,
    Guid? PharmacyOrderId = null,
    DateTimeOffset? RequiredBy = null,
    string? Notes = null,
    decimal? TotalVolumeMl = null,
    decimal? InfusionRateMlPerHour = null,
    int? InfusionDurationMinutes = null,
    DateTimeOffset? AdministerAt = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:prepare";

    public string EntityName => "CompoundingOrder";

    public string? EntityId => null;
}

public sealed class CreateCompoundingOrderCommandValidator : AbstractValidator<CreateCompoundingOrderCommand>
{
    public CreateCompoundingOrderCommandValidator()
    {
        RuleFor(x => x.CompoundingFormulaVersionId).NotEmpty();
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.RequestedQuantity).GreaterThan(0);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.TotalVolumeMl).GreaterThan(0).When(x => x.TotalVolumeMl is not null);
        RuleFor(x => x.InfusionRateMlPerHour).GreaterThan(0).When(x => x.InfusionRateMlPerHour is not null);
        RuleFor(x => x.InfusionDurationMinutes).GreaterThan(0).When(x => x.InfusionDurationMinutes is not null);
    }
}

public sealed class CreateCompoundingOrderCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock) : IRequestHandler<CreateCompoundingOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCompoundingOrderCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var version = await dbContext.CompoundingFormulaVersions.AsNoTracking()
            .Where(v => v.Id == request.CompoundingFormulaVersionId)
            .Join(dbContext.CompoundingFormulas.AsNoTracking(), v => v.CompoundingFormulaId, f => f.Id,
                (v, f) => new { v.Status, f.CompoundingType, f.IsActive })
            .FirstOrDefaultAsync(cancellationToken);

        if (version is null)
            return Result.Failure<Guid>(Error.NotFound("CompoundingFormulaVersion.NotFound", "The requested formula version does not exist."));

        // Only a published recipe may be produced from: a draft is still being written and a retired
        // one was withdrawn for a reason (spec §33).
        if (version.Status is not FormulaVersionStatus.Published)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "CompoundingOrder.VersionNotProducible", $"A '{version.Status}' formula version cannot be produced from."));
        }

        if (!version.IsActive)
            return Result.Failure<Guid>(Error.Conflict("CompoundingOrder.FormulaInactive", "This formula has been deactivated."));

        var locationGuard = await CheckLocationAsync(request.PharmacyLocationId, version.CompoundingType, cancellationToken);
        if (locationGuard is not null)
            return Result.Failure<Guid>(locationGuard);

        if (request.PatientId is { } patientId)
        {
            var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == patientId, cancellationToken);

            if (!patientExists)
                return Result.Failure<Guid>(Error.Validation("CompoundingOrder.InvalidPatient", "The specified patient does not exist."));
        }

        var number = await documentNumberGenerator.GenerateAsync("CMPD", cancellationToken);

        try
        {
            var order = CompoundingOrder.Create(
                number, request.CompoundingFormulaVersionId, request.PharmacyLocationId, request.RequestedQuantity,
                userId, clock.UtcNow, request.PatientId, request.EncounterId, request.PharmacyOrderId,
                request.RequiredBy, request.Notes, request.TotalVolumeMl, request.InfusionRateMlPerHour,
                request.InfusionDurationMinutes, request.AdministerAt);

            await unitOfWork.Repository<CompoundingOrder>().AddAsync(order, cancellationToken);

            // The containment checklist is attached at request time so it is in front of the preparer
            // before they start, not produced afterwards as paperwork (spec §35).
            if (version.CompoundingType is CompoundingType.Hazardous)
                await SafetyChecklistBuilder.AddChecklistAsync(dbContext, order.Id, cancellationToken);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(order.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CompoundingOrder.InvalidRequest", ex.Message));
        }
    }

    private async Task<Error?> CheckLocationAsync(
        Guid pharmacyLocationId, CompoundingType compoundingType, CancellationToken cancellationToken)
    {
        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == pharmacyLocationId && l.IsActive, cancellationToken);

        if (location is null)
            return Error.Validation("CompoundingOrder.InvalidLocation", "The selected pharmacy location is not active.");

        if (!location.AllowsCompounding)
            return Error.Conflict("CompoundingOrder.LocationNotAuthorized", "This pharmacy location is not set up for compounding.");

        // A hazardous preparation belongs in a location licensed for hazardous handling; nothing else
        // in the system will stop it later (spec §35).
        if (compoundingType is CompoundingType.Hazardous && !location.AllowsHazardous)
        {
            return Error.Conflict(
                "CompoundingOrder.LocationNotAuthorizedForHazardous",
                "This pharmacy location is not authorized for hazardous preparations.");
        }

        return null;
    }
}

public sealed record CancelCompoundingOrderCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:prepare";

    public string EntityName => "CompoundingOrder";

    public string? EntityId => Id.ToString();
}

public sealed class CancelCompoundingOrderCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CancelCompoundingOrderCommand, Result>
{
    public async Task<Result> Handle(CancelCompoundingOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.CompoundingOrders.FirstOrDefaultAsync(o => o.Id == request.Id, cancellationToken);

        if (order is null)
            return Result.Failure(Error.NotFound("CompoundingOrder.NotFound", "The requested compounding order does not exist."));

        var prepared = await dbContext.CompoundedPreparations.AsNoTracking()
            .AnyAsync(p => p.CompoundingOrderId == order.Id && p.Status != PreparationStatus.Rejected, cancellationToken);

        if (prepared)
        {
            return Result.Failure(Error.Conflict(
                "CompoundingOrder.AlreadyPrepared", "Something has already been made against this order; it cannot be cancelled."));
        }

        try
        {
            order.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CompoundingOrder.CannotCancel", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Preparation read --------------------------------------------------------------------------

internal static class PreparationReader
{
    internal static async Task<List<CompoundedPreparationDto>> BuildAsync(
        IApplicationDbContext dbContext,
        IQueryable<CompoundedPreparation> query,
        DateTimeOffset asOf,
        CancellationToken cancellationToken)
    {
        var preparations = await query.ToListAsync(cancellationToken);

        if (preparations.Count == 0)
            return [];

        var ids = preparations.Select(p => p.Id).ToList();

        var uses = await dbContext.CompoundingIngredientUses.AsNoTracking()
            .Where(u => ids.Contains(u.CompoundedPreparationId))
            .Select(u => new
            {
                Use = u,
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == u.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                ProductName = dbContext.MedicationProducts.Where(p => p.Id == u.MedicationProductId)
                    .Select(p => p.BrandNameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var versionIds = preparations.Select(p => p.CompoundingFormulaVersionId).Distinct().ToList();
        var versions = await dbContext.CompoundingFormulaVersions.AsNoTracking()
            .Where(v => versionIds.Contains(v.Id))
            .ToListAsync(cancellationToken);

        var formulaIds = versions.Select(v => v.CompoundingFormulaId).Distinct().ToList();
        var formulaNames = await dbContext.CompoundingFormulas.AsNoTracking()
            .Where(f => formulaIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, f => f.NameEn, cancellationToken);

        var orderIds = preparations.Select(p => p.CompoundingOrderId).Distinct().ToList();
        var orderNumbers = await dbContext.CompoundingOrders.AsNoTracking()
            .Where(o => orderIds.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, o => o.Number, cancellationToken);

        var locationIds = preparations.Select(p => p.PharmacyLocationId).Distinct().ToList();
        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var patientIds = preparations.Where(p => p.PatientId is not null).Select(p => p.PatientId!.Value).Distinct().ToList();
        var patients = patientIds.Count == 0
            ? []
            : await dbContext.Patients.AsNoTracking()
                .Where(p => patientIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Name.FirstName, p.Name.LastName })
                .ToDictionaryAsync(p => p.Id, p => $"{p.FirstName} {p.LastName}", cancellationToken);

        var userIds = preparations.Select(p => p.PreparedByUserId)
            .Concat(preparations.Where(p => p.CheckedByUserId is not null).Select(p => p.CheckedByUserId!.Value))
            .Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}", cancellationToken);

        var reasonIds = preparations.Where(p => p.RejectionReasonItemId is not null)
            .Select(p => p.RejectionReasonItemId!.Value).Distinct().ToList();
        var reasons = reasonIds.Count == 0
            ? []
            : await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => reasonIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        return preparations.Select(p =>
        {
            var version = versions.FirstOrDefault(v => v.Id == p.CompoundingFormulaVersionId);

            return new CompoundedPreparationDto(
                p.Id,
                p.BatchNumber,
                p.CompoundingOrderId,
                orderNumbers.GetValueOrDefault(p.CompoundingOrderId, string.Empty),
                p.CompoundingFormulaVersionId,
                version is null ? string.Empty : formulaNames.GetValueOrDefault(version.CompoundingFormulaId, string.Empty),
                version?.Version ?? 0,
                p.PharmacyLocationId,
                locations.GetValueOrDefault(p.PharmacyLocationId, string.Empty),
                p.PatientId,
                p.PatientId is { } pid ? patients.GetValueOrDefault(pid) : null,
                p.Status,
                p.PreparedByUserId,
                users.GetValueOrDefault(p.PreparedByUserId, string.Empty),
                p.PreparedAt,
                p.ActualYield,
                version?.ExpectedYield ?? 0,
                p.YieldVariance,
                version?.IsYieldWithinTolerance(p.ActualYield) ?? true,
                p.CheckedByUserId,
                p.CheckedByUserId is { } checkedBy ? users.GetValueOrDefault(checkedBy) : null,
                p.CheckedAt,
                p.BeyondUseDate,
                p.IsDispensableOn(asOf),
                p.WorkAreaReference,
                p.CleanRoomWorkAreaId,
                p.RejectionReasonItemId,
                p.RejectionReasonItemId is { } reason ? reasons.GetValueOrDefault(reason) : null,
                p.RejectionNotes,
                p.Notes,
                uses.Where(u => u.Use.CompoundedPreparationId == p.Id)
                    .Select(u => new IngredientUseDto(
                        u.Use.Id,
                        u.Use.MedicationConceptId,
                        u.MedicationName ?? string.Empty,
                        u.Use.MedicationProductId,
                        u.ProductName ?? string.Empty,
                        u.Use.Quantity,
                        u.Use.PlannedQuantity,
                        u.Use.QuantityDeviation,
                        u.Use.StockLotId,
                        u.Use.LotNumber,
                        u.Use.ExpiryDate,
                        u.Use.InventoryTransactionId))
                    .ToList());
        }).ToList();
    }
}

public sealed record ListPreparationsQuery(
    Guid? CompoundingOrderId = null,
    Guid? PharmacyLocationId = null,
    PreparationStatus? Status = null,
    Guid? PatientId = null,
    int Limit = 100) : IQuery<Result<IReadOnlyList<CompoundedPreparationDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

public sealed class ListPreparationsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<ListPreparationsQuery, Result<IReadOnlyList<CompoundedPreparationDto>>>
{
    public async Task<Result<IReadOnlyList<CompoundedPreparationDto>>> Handle(
        ListPreparationsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CompoundedPreparations.AsNoTracking();

        if (request.CompoundingOrderId is { } orderId)
            query = query.Where(p => p.CompoundingOrderId == orderId);

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(p => p.PharmacyLocationId == locationId);

        if (request.Status is { } status)
            query = query.Where(p => p.Status == status);

        if (request.PatientId is { } patientId)
            query = query.Where(p => p.PatientId == patientId);

        var rows = await PreparationReader.BuildAsync(
            dbContext, query.Take(Math.Clamp(request.Limit, 1, 500)), clock.UtcNow, cancellationToken);

        var sorted = rows.OrderByDescending(p => p.PreparedAt).ToList();

        return Result.Success<IReadOnlyList<CompoundedPreparationDto>>(sorted);
    }
}

public sealed record GetPreparationQuery(Guid Id)
    : IQuery<Result<CompoundedPreparationDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:compounding:read";
}

public sealed class GetPreparationQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetPreparationQuery, Result<CompoundedPreparationDto>>
{
    public async Task<Result<CompoundedPreparationDto>> Handle(
        GetPreparationQuery request, CancellationToken cancellationToken)
    {
        var rows = await PreparationReader.BuildAsync(
            dbContext,
            dbContext.CompoundedPreparations.AsNoTracking().Where(p => p.Id == request.Id),
            clock.UtcNow,
            cancellationToken);

        return rows.Count == 0
            ? Result.Failure<CompoundedPreparationDto>(Error.NotFound("CompoundedPreparation.NotFound", "The requested preparation does not exist."))
            : Result.Success(rows[0]);
    }
}

// ---- Recording a preparation -------------------------------------------------------------------

public sealed record PreparationIngredientInput(
    Guid MedicationProductId,
    decimal Quantity,
    Guid? StockLotId = null);

/// <summary>
/// Records a batch that was physically made (spec §33, §34). One command, because the ingredient
/// consumption and the preparation record must not be able to drift apart: if any ingredient cannot
/// be issued from stock the whole thing fails and nothing is written.
///
/// The batch is created <see cref="PreparationStatus.AwaitingCheck"/> — making it is not releasing it.
/// </summary>
public sealed record RecordPreparationCommand(
    Guid CompoundingOrderId,
    decimal ActualYield,
    IReadOnlyList<PreparationIngredientInput> Ingredients,
    string? WorkAreaReference = null,
    Guid? CleanRoomWorkAreaId = null,
    bool YieldVarianceAcknowledged = false,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:prepare";

    public string EntityName => "CompoundedPreparation";

    public string? EntityId => CompoundingOrderId.ToString();
}

public sealed class RecordPreparationCommandValidator : AbstractValidator<RecordPreparationCommand>
{
    public RecordPreparationCommandValidator()
    {
        RuleFor(x => x.CompoundingOrderId).NotEmpty();
        RuleFor(x => x.ActualYield).GreaterThan(0);
        RuleFor(x => x.WorkAreaReference).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Ingredients).NotEmpty().WithMessage("A preparation must record the ingredients it consumed.");
        RuleForEach(x => x.Ingredients).ChildRules(ingredient =>
        {
            ingredient.RuleFor(i => i.MedicationProductId).NotEmpty();
            ingredient.RuleFor(i => i.Quantity).GreaterThan(0);
        });
    }
}

public sealed class RecordPreparationCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    INutritionSafetyEvaluator nutritionSafetyEvaluator) : IRequestHandler<RecordPreparationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordPreparationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } preparerId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var order = await dbContext.CompoundingOrders.FirstOrDefaultAsync(o => o.Id == request.CompoundingOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("CompoundingOrder.NotFound", "The requested compounding order does not exist."));

        if (order.Status is not (CompoundingOrderStatus.Requested or CompoundingOrderStatus.InPreparation))
        {
            return Result.Failure<Guid>(Error.Conflict(
                "CompoundedPreparation.OrderNotOpen", $"A compounding order in status '{order.Status}' cannot be prepared."));
        }

        var version = await dbContext.CompoundingFormulaVersions.AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == order.CompoundingFormulaVersionId, cancellationToken);

        if (version is null)
            return Result.Failure<Guid>(Error.NotFound("CompoundingFormulaVersion.NotFound", "The order's formula version no longer exists."));

        // A yield outside the published tolerance is not blocked -- it is made explicit. The preparer
        // has to say they are aware of it, and it stays on the record either way (spec §33).
        if (!version.IsYieldWithinTolerance(request.ActualYield) && !request.YieldVarianceAcknowledged)
        {
            return Result.Failure<Guid>(Error.Validation(
                "CompoundedPreparation.YieldOutOfTolerance",
                $"The actual yield is outside the formula's {version.YieldTolerancePercent}% tolerance. Acknowledge the variance to continue."));
        }

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == order.PharmacyLocationId && l.IsActive, cancellationToken);

        if (location is null)
            return Result.Failure<Guid>(Error.Validation("CompoundedPreparation.InvalidLocation", "The order's pharmacy location is not active."));

        var formula = await dbContext.CompoundingFormulas.AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == version.CompoundingFormulaId, cancellationToken);

        if (formula is null)
            return Result.Failure<Guid>(Error.NotFound("CompoundingFormula.NotFound", "The order's formula no longer exists."));

        var hazardGuard = await CheckHazardousPreconditionsAsync(order, formula, cancellationToken);
        if (hazardGuard is not null)
            return Result.Failure<Guid>(hazardGuard);

        // A breached hard limit refuses the bag outright and names the limit (spec §36). Refused here,
        // at the moment somebody would physically make it, rather than at release: a precipitating
        // admixture that has already been compounded is waste and a near miss, not a save.
        if (formula.CompoundingType is CompoundingType.ParenteralNutrition)
        {
            var safety = await nutritionSafetyEvaluator.EvaluateAsync(order.Id, cancellationToken);

            if (!safety.IsSafe)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "CompoundedPreparation.NutritionLimitBreached",
                    string.Join(" ", safety.Breaches.Select(b => b.Message))));
            }
        }

        var recipe = await dbContext.CompoundingFormulaIngredients.AsNoTracking()
            .Where(i => i.CompoundingFormulaVersionId == version.Id)
            .ToListAsync(cancellationToken);

        var productsResult = await LoadProductsAsync(request, cancellationToken);
        if (productsResult.IsFailure)
            return Result.Failure<Guid>(productsResult.FirstError);

        var products = productsResult.Value;

        // Every ingredient the recipe calls for has to be accounted for. A silently missing ingredient
        // is a different preparation than the one the formula describes (spec §33).
        var suppliedConcepts = request.Ingredients
            .Select(i => products[i.MedicationProductId].MedicationConceptId).ToHashSet();

        if (recipe.Exists(i => !suppliedConcepts.Contains(i.MedicationConceptId)))
        {
            return Result.Failure<Guid>(Error.Validation(
                "CompoundedPreparation.MissingIngredient",
                "Every ingredient in the formula must be recorded, including any that was substituted."));
        }

        var batchNumber = await documentNumberGenerator.GenerateAsync("CBATCH", cancellationToken);

        CompoundedPreparation preparation;

        try
        {
            preparation = CompoundedPreparation.Create(
                batchNumber, order.Id, version.Id, order.PharmacyLocationId, preparerId, clock.UtcNow,
                request.ActualYield, version.ExpectedYield, order.PatientId, version.BeyondUseHours,
                request.WorkAreaReference, request.CleanRoomWorkAreaId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CompoundedPreparation.InvalidRequest", ex.Message));
        }

        await unitOfWork.Repository<CompoundedPreparation>().AddAsync(preparation, cancellationToken);

        // A nutrition batch carries what the governed configuration made of it, snapshotted here so the
        // batch record stays readable after the configuration moves on (spec §36).
        if (formula.CompoundingType is CompoundingType.ParenteralNutrition)
        {
            var nutrition = await NutritionCalculator.CalculateAsync(dbContext, order.Id, cancellationToken);
            preparation.RecordNutritionTotals(
                nutrition.TotalVolumeMl, nutrition.TotalKilocalories, nutrition.OsmolarityMOsmPerL);

            // The factors that produced those totals, as they stood right now. A profile is edited in
            // place, so without this a bag made last month can be explained only with this month's
            // numbers (spec §36).
            foreach (var factor in await NutritionFactorSnapshot.CaptureAsync(dbContext, order.Id, preparation.Id, cancellationToken))
                dbContext.PreparationNutritionFactors.Add(factor);
        }

        var uses = new List<CompoundingIngredientUse>();

        // The unit an ingredient quantity is counted in (HIS-110). It is the item's stock unit, and
        // saying so is the whole change: the number below goes straight to StockIssueRequest, so it
        // has always BEEN stock units and nothing in the row said so. Recording it changes no
        // arithmetic and makes the next reader's assumption checkable instead of inherited.
        var stockUnits = await dbContext.Items.AsNoTracking()
            .Where(i => request.Ingredients.Select(x => products[x.MedicationProductId].InventoryItemId).Contains(i.Id))
            .Select(i => new { i.Id, i.BaseUomId })
            .ToDictionaryAsync(i => i.Id, i => (Guid?)i.BaseUomId, cancellationToken);

        foreach (var input in request.Ingredients)
        {
            var product = products[input.MedicationProductId];

            // What the scaled recipe called for, kept beside what was actually used so a deviation
            // stays visible rather than being absorbed into the number.
            var planned = recipe.FirstOrDefault(i => i.MedicationConceptId == product.MedicationConceptId)
                ?.QuantityFor(version.ExpectedYield, request.ActualYield);

            uses.Add(CompoundingIngredientUse.Create(
                preparation.Id, product.MedicationConceptId, product.Id, product.InventoryItemId,
                input.Quantity, input.StockLotId, planned,
                stockUnits.GetValueOrDefault(product.InventoryItemId)));
        }

        foreach (var use in uses)
        {
            var issue = await stockGateway.IssueAsync(
                new StockIssueRequest(
                    use.InventoryItemId,
                    location.WarehouseId,
                    use.Quantity,
                    use.StockSourceKey,
                    ReasonCode: "PHARMACY-COMPOUNDING",
                    StockLotId: use.StockLotId,
                    LocationId: location.WarehouseLocationId),
                cancellationToken);

            // Failing here rolls the whole command back: a preparation record whose ingredients were
            // never taken off the shelf would be a lie about both (spec §51).
            if (issue.IsFailure)
                return Result.Failure<Guid>(issue.FirstError);

            use.AttachInventoryTransaction(issue.Value);
        }

        await StampLotDetailsAsync(uses, cancellationToken);

        dbContext.CompoundingIngredientUses.AddRange(uses);

        if (order.Status is CompoundingOrderStatus.Requested)
            order.MarkInPreparation();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(preparation.Id);
    }

    /// <summary>
    /// What a hazardous batch has to have in place before anyone starts (spec §35): patient parameters
    /// that a pharmacist has verified, and a containment checklist with nothing still unanswered.
    /// </summary>
    private async Task<Error?> CheckHazardousPreconditionsAsync(
        CompoundingOrder order, CompoundingFormula formula, CancellationToken cancellationToken)
    {
        if (formula.CompoundingType is not CompoundingType.Hazardous)
            return null;

        var context = await dbContext.PreparationClinicalContexts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CompoundingOrderId == order.Id, cancellationToken);

        if (context is null || !context.IsVerified)
        {
            return Error.Conflict(
                "CompoundedPreparation.ParametersNotVerified",
                "Record the patient parameters and have a pharmacist verify them before preparing a hazardous batch.");
        }

        var unanswered = await dbContext.PreparationSafetyChecks.AsNoTracking()
            .AnyAsync(c => c.CompoundingOrderId == order.Id && c.IsMandatory && c.Status == SafetyCheckStatus.Pending,
                cancellationToken);

        if (unanswered)
        {
            return Error.Conflict(
                "CompoundedPreparation.SafetyChecklistIncomplete",
                "Every mandatory hazardous-handling check must be answered before preparing this batch.");
        }

        return null;
    }

    private async Task<Result<Dictionary<Guid, ProductRow>>> LoadProductsAsync(
        RecordPreparationCommand request, CancellationToken cancellationToken)
    {
        var productIds = request.Ingredients.Select(i => i.MedicationProductId).Distinct().ToList();

        var products = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => productIds.Contains(p.Id) && p.IsActive)
            .Select(p => new ProductRow(p.Id, p.MedicationConceptId, p.InventoryItemId))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        if (products.Count != productIds.Count)
        {
            return Result.Failure<Dictionary<Guid, ProductRow>>(Error.Validation(
                "CompoundedPreparation.InvalidProduct", "One of the recorded ingredient products does not exist or is no longer active."));
        }

        return Result.Success(products);
    }

    private async Task StampLotDetailsAsync(List<CompoundingIngredientUse> uses, CancellationToken cancellationToken)
    {
        var lotIds = uses.Where(u => u.StockLotId is not null).Select(u => u.StockLotId!.Value).Distinct().ToList();

        if (lotIds.Count == 0)
            return;

        var lots = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id))
            .Select(l => new { l.Id, l.LotNumber, l.ExpiryDate })
            .ToListAsync(cancellationToken);

        foreach (var use in uses.Where(u => u.StockLotId is not null))
        {
            var lot = lots.FirstOrDefault(l => l.Id == use.StockLotId);
            if (lot is not null)
                use.StampLot(lot.LotNumber, lot.ExpiryDate);
        }
    }

    private sealed record ProductRow(Guid Id, Guid MedicationConceptId, Guid InventoryItemId);
}

// ---- Final check ---------------------------------------------------------------------------------

/// <summary>
/// Releases a preparation after the independent check (spec §34, §35). <paramref name="ConfirmedChecks"/>
/// carries the dimensions the checker confirmed one by one; a hazardous preparation cannot be released
/// without all of them, because "checked" as a single flag is not the control the requirement asks for.
/// </summary>
public sealed record ReleasePreparationCommand(
    Guid Id,
    IReadOnlyList<PreparationCheckDimension>? ConfirmedChecks = null,
    string? CheckNotes = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:release";

    public string EntityName => "CompoundedPreparation";

    public string? EntityId => Id.ToString();
}

public sealed record RejectPreparationCommand(Guid Id, Guid ReasonItemId, string? Notes = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:release";

    public string EntityName => "CompoundedPreparation";

    public string? EntityId => Id.ToString();
}

public sealed record QuarantinePreparationCommand(Guid Id, Guid ReasonItemId, string? Notes = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:release";

    public string EntityName => "CompoundedPreparation";

    public string? EntityId => Id.ToString();
}

public sealed record DestroyPreparationCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:compounding:release";

    public string EntityName => "CompoundedPreparation";

    public string? EntityId => Id.ToString();
}

public sealed class RejectPreparationCommandValidator : AbstractValidator<RejectPreparationCommand>
{
    public RejectPreparationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty().WithMessage("A coded rejection reason is required.");
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class QuarantinePreparationCommandValidator : AbstractValidator<QuarantinePreparationCommand>
{
    public QuarantinePreparationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty().WithMessage("A coded reason is required.");
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

/// <summary>
/// The independent final check and everything that follows from it (spec §34). The checker can never
/// be the preparer -- the entity refuses that outright, so this handler only has to supply who is
/// asking.
/// </summary>
public sealed class PreparationLifecycleHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    GreenLand.Application.Features.Pharmacy.Environment.IEnvironmentalReleaseGate environmentalReleaseGate,
    GreenLand.Application.Features.Pharmacy.Oncology.IOncologyProtocolReleaseGate oncologyReleaseGate)
    : IRequestHandler<ReleasePreparationCommand, Result>,
        IRequestHandler<RejectPreparationCommand, Result>,
        IRequestHandler<QuarantinePreparationCommand, Result>,
        IRequestHandler<DestroyPreparationCommand, Result>
{
    public async Task<Result> Handle(ReleasePreparationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } checkerId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var preparation = await LoadAsync(request.Id, cancellationToken);

        if (preparation is null)
            return Result.Failure(Error.NotFound("CompoundedPreparation.NotFound", "The requested preparation does not exist."));

        var confirmed = request.ConfirmedChecks ?? [];

        var isHazardous = await dbContext.CompoundingFormulaVersions.AsNoTracking()
            .Where(v => v.Id == preparation.CompoundingFormulaVersionId)
            .Join(dbContext.CompoundingFormulas.AsNoTracking(), v => v.CompoundingFormulaId, f => f.Id,
                (v, f) => f.CompoundingType)
            .FirstOrDefaultAsync(cancellationToken) is CompoundingType.Hazardous;

        if (isHazardous && PreparationCheckDimensions.All.Any(dimension => !confirmed.Contains(dimension)))
        {
            return Result.Failure(Error.Validation(
                "CompoundedPreparation.DoubleCheckIncomplete",
                "Releasing a hazardous preparation requires confirming the drug, dose, patient, diluent, concentration and calculated volume."));
        }

        // The room is a control like the second pharmacist is (spec §34): a sterile batch compounded
        // in an area nobody can vouch for has not been made under the conditions its formula assumes.
        // Asked of the gate rather than derived here, so the dispensing side and this side cannot
        // drift apart about what "a valid reading" means.
        var environment = await environmentalReleaseGate.EvaluateAsync(preparation.Id, cancellationToken);

        if (!environment.IsAllowed)
        {
            return Result.Failure(Error.Conflict(
                $"CompoundedPreparation.{environment.Refusal}",
                environment.Message ?? "The clean-room conditions for this batch could not be confirmed."));
        }

        // A chemotherapy dose the regimen does not account for is not refused -- reducing a cytotoxic
        // for toxicity is ordinary practice -- but it may not be silent. Until the coded reason and
        // the second pharmacist are both there, the batch stays where it is (spec §35).
        var protocol = await oncologyReleaseGate.EvaluateAsync(preparation.CompoundingOrderId, cancellationToken);

        if (protocol.IsFailure)
            return protocol;

        try
        {
            preparation.Release(checkerId, clock.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("CompoundedPreparation.SelfCheck", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CompoundedPreparation.CannotRelease", ex.Message));
        }

        // Each confirmed dimension is its own attributed row: afterwards it is visible exactly what the
        // second pharmacist checked, not merely that they pressed a button.
        foreach (var dimension in confirmed.Distinct())
        {
            dbContext.PreparationVerificationChecks.Add(PreparationVerificationCheck.Create(
                preparation.Id, dimension, checkerId, clock.UtcNow, request.CheckNotes));
        }

        var order = await dbContext.CompoundingOrders
            .FirstOrDefaultAsync(o => o.Id == preparation.CompoundingOrderId, cancellationToken);

        if (order is { Status: CompoundingOrderStatus.InPreparation })
            order.MarkCompleted();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> Handle(RejectPreparationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } checkerId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var preparation = await LoadAsync(request.Id, cancellationToken);

        if (preparation is null)
            return Result.Failure(Error.NotFound("CompoundedPreparation.NotFound", "The requested preparation does not exist."));

        var reasonValid = await ReasonExistsAsync(request.ReasonItemId, cancellationToken);

        if (!reasonValid)
            return Result.Failure(Error.Validation("CompoundedPreparation.InvalidReason", "The selected rejection reason is not a valid catalog entry."));

        try
        {
            preparation.Reject(checkerId, clock.UtcNow, request.ReasonItemId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("CompoundedPreparation.InvalidRejection", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CompoundedPreparation.CannotReject", ex.Message));
        }

        // The order goes back to the queue: it still has not been satisfied, and the failed batch is
        // kept as part of the quality record rather than erased (spec §33).
        var order = await dbContext.CompoundingOrders
            .FirstOrDefaultAsync(o => o.Id == preparation.CompoundingOrderId, cancellationToken);

        if (order is { Status: CompoundingOrderStatus.InPreparation })
            order.ReturnToQueue();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> Handle(QuarantinePreparationCommand request, CancellationToken cancellationToken)
    {
        var preparation = await LoadAsync(request.Id, cancellationToken);

        if (preparation is null)
            return Result.Failure(Error.NotFound("CompoundedPreparation.NotFound", "The requested preparation does not exist."));

        var reasonValid = await ReasonExistsAsync(request.ReasonItemId, cancellationToken);

        if (!reasonValid)
            return Result.Failure(Error.Validation("CompoundedPreparation.InvalidReason", "The selected reason is not a valid catalog entry."));

        try
        {
            preparation.Quarantine(request.ReasonItemId, request.Notes);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CompoundedPreparation.CannotQuarantine", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> Handle(DestroyPreparationCommand request, CancellationToken cancellationToken)
    {
        var preparation = await LoadAsync(request.Id, cancellationToken);

        if (preparation is null)
            return Result.Failure(Error.NotFound("CompoundedPreparation.NotFound", "The requested preparation does not exist."));

        try
        {
            preparation.Destroy();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CompoundedPreparation.CannotDestroy", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    private Task<CompoundedPreparation?> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.CompoundedPreparations.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    private Task<bool> ReasonExistsAsync(Guid reasonItemId, CancellationToken cancellationToken) =>
        dbContext.ClinicalCatalogItems.AsNoTracking().AnyAsync(i => i.Id == reasonItemId && i.IsActive, cancellationToken);
}
