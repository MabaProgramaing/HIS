using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Kits;

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record KitTemplateLineDto(
    Guid Id,
    Guid MedicationProductId,
    string ProductCode,
    string MedicationGenericName,
    Guid InventoryItemId,
    decimal Quantity,
    bool RequiresWitness,
    bool IsActive);

public sealed record KitTemplateDto(
    Guid Id,
    string Code,
    string NameEn,
    string? NameAr,
    MedicationKitKind Kind,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    int ExpiryWarningDays,
    bool RequiresWitness,
    bool IsActive,
    string? Notes,
    IReadOnlyList<KitTemplateLineDto> Lines);

public sealed record KitComponentDto(
    Guid Id,
    Guid MedicationProductId,
    string ProductCode,
    string MedicationGenericName,
    Guid InventoryItemId,
    decimal Quantity,
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    decimal UsedQuantity,
    decimal ReturnedQuantity,
    decimal RemainingQuantity,
    bool RequiresWitness);

public sealed record KitInstanceDto(
    Guid Id,
    Guid KitTemplateId,
    string TemplateCode,
    string TemplateNameEn,
    MedicationKitKind Kind,
    string Code,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    Guid? WardId,
    string? WardNameEn,
    string? LocationNote,
    MedicationKitStatus Status,
    string? SealNumber,
    DateTimeOffset? SealedAt,
    string? SealedByName,
    int CycleCount,
    DateOnly? EarliestComponentExpiry,
    bool IsExpiringSoon,
    int ExpiryWarningDays,
    bool RequiresWitness,
    DateTimeOffset? SealBrokenAt,
    string? SealBrokenByName,
    Guid? PatientId,
    string? PatientName,
    string? ProcedureReference,
    string? UseReason,
    DateTimeOffset? ReconciledAt,
    string? ReconciledByName,
    string? ReconciliationWitnessName,
    IReadOnlyList<KitComponentDto> Components);

// ---- Templates -----------------------------------------------------------------------------------

public sealed record KitTemplatesQuery(Guid? PharmacyLocationId = null, bool ActiveOnly = true)
    : IQuery<Result<IReadOnlyList<KitTemplateDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:kits:read";
}

public sealed class KitTemplatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<KitTemplatesQuery, Result<IReadOnlyList<KitTemplateDto>>>
{
    public async Task<Result<IReadOnlyList<KitTemplateDto>>> Handle(KitTemplatesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.MedicationKitTemplates.AsNoTracking().Include(t => t.Lines).AsQueryable();

        if (request.ActiveOnly)
            query = query.Where(t => t.IsActive);

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(t => t.PharmacyLocationId == locationId);

        var templates = await query.ToListAsync(cancellationToken);

        if (templates.Count == 0)
            return Result.Success<IReadOnlyList<KitTemplateDto>>([]);

        var productIds = templates.SelectMany(t => t.Lines).Select(l => l.MedicationProductId).Distinct().ToList();
        var products = await KitReader.ProductsAsync(dbContext, productIds, cancellationToken);

        var locationIds = templates.Select(t => t.PharmacyLocationId).Distinct().ToList();
        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var dtos = templates
            .OrderBy(t => t.Code)
            .Select(template => new KitTemplateDto(
                template.Id,
                template.Code,
                template.NameEn,
                template.NameAr,
                template.Kind,
                template.PharmacyLocationId,
                locations.GetValueOrDefault(template.PharmacyLocationId) ?? string.Empty,
                template.ExpiryWarningDays,
                template.RequiresWitness,
                template.IsActive,
                template.Notes,
                template.Lines
                    .Where(line => line.IsActive)
                    .Select(line =>
                    {
                        var product = products.GetValueOrDefault(line.MedicationProductId);

                        return new KitTemplateLineDto(
                            line.Id,
                            line.MedicationProductId,
                            product.Code ?? string.Empty,
                            product.GenericName ?? string.Empty,
                            line.InventoryItemId,
                            line.Quantity,
                            line.RequiresWitness,
                            line.IsActive);
                    })
                    .ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<KitTemplateDto>>(dtos);
    }
}

public sealed record KitTemplateLineInput(Guid MedicationProductId, decimal Quantity);

public sealed record SaveKitTemplateCommand(
    Guid? Id,
    string Code,
    string NameEn,
    string? NameAr,
    MedicationKitKind Kind,
    Guid PharmacyLocationId,
    int ExpiryWarningDays,
    IReadOnlyList<KitTemplateLineInput> Lines,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:kits:govern";

    public string EntityName => "MedicationKitTemplate";
}

public sealed class SaveKitTemplateCommandValidator : AbstractValidator<SaveKitTemplateCommand>
{
    public SaveKitTemplateCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.ExpiryWarningDays).InclusiveBetween(1, 365);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.MedicationProductId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0);
        });
    }
}

public sealed class SaveKitTemplateCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SaveKitTemplateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveKitTemplateCommand request, CancellationToken cancellationToken)
    {
        var productIds = request.Lines.Select(l => l.MedicationProductId).Distinct().ToList();

        var products = await (
            from product in dbContext.MedicationProducts.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
            where productIds.Contains(product.Id)
            select new { product.Id, product.InventoryItemId, concept.IsControlled, concept.IsHighAlert })
            .ToListAsync(cancellationToken);

        if (products.Count != productIds.Count)
            return Result.Failure<Guid>(Error.Validation("Kit.InvalidProduct", "One or more products do not exist."));

        var template = request.Id is { } id
            ? await dbContext.MedicationKitTemplates.Include(t => t.Lines).FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            : null;

        if (request.Id is not null && template is null)
            return Result.Failure<Guid>(Error.NotFound("Kit.TemplateNotFound", "That kit template no longer exists."));

        try
        {
            if (template is null)
            {
                template = MedicationKitTemplate.Create(
                    request.Code, request.NameEn, request.PharmacyLocationId, request.Kind,
                    request.NameAr, request.ExpiryWarningDays, request.Notes);

                dbContext.MedicationKitTemplates.Add(template);
            }
            else
            {
                template.Update(request.NameEn, request.NameAr, request.Kind, request.ExpiryWarningDays, request.Notes);
                template.Activate();
            }

            var keep = new HashSet<Guid>();

            foreach (var input in request.Lines)
            {
                var product = products.First(p => p.Id == input.MedicationProductId);
                var requiresWitness = product.IsControlled || product.IsHighAlert;
                var existing = template.Lines.FirstOrDefault(l => l.MedicationProductId == input.MedicationProductId && l.IsActive);

                if (existing is null)
                {
                    existing = template.AddLine(input.MedicationProductId, product.InventoryItemId, input.Quantity, requiresWitness);

                    // Explicit, for the same reason as a kit component: a client-keyed child added to
                    // a tracked parent is otherwise inferred as Modified and updates a row that is
                    // not there.
                    dbContext.MedicationKitTemplateLines.Add(existing);
                }
                else
                {
                    existing.UpdateQuantity(input.Quantity, requiresWitness);
                }

                keep.Add(existing.Id);
            }

            foreach (var dropped in template.Lines.Where(l => l.IsActive && !keep.Contains(l.Id)).ToList())
                template.RemoveLine(dropped.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Kit.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Kit.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(template.Id);
    }
}

// ---- Instances -----------------------------------------------------------------------------------

public sealed record KitInstancesQuery(
    Guid? KitTemplateId = null,
    Guid? WardId = null,
    Guid? PharmacyLocationId = null,
    MedicationKitStatus? Status = null,
    bool ExpiringOnly = false)
    : IQuery<Result<IReadOnlyList<KitInstanceDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:kits:read";
}

/// <summary>The kit board (spec §38): every unit, where it stands, whether its seal is intact and what is about to expire in it.</summary>
public sealed class KitInstancesQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<KitInstancesQuery, Result<IReadOnlyList<KitInstanceDto>>>
{
    public async Task<Result<IReadOnlyList<KitInstanceDto>>> Handle(KitInstancesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.MedicationKits.AsNoTracking().Include(k => k.Components).Where(k => k.IsActive);

        if (request.KitTemplateId is { } templateId)
            query = query.Where(k => k.KitTemplateId == templateId);

        if (request.WardId is { } wardId)
            query = query.Where(k => k.WardId == wardId);

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(k => k.PharmacyLocationId == locationId);

        if (request.Status is { } status)
            query = query.Where(k => k.Status == status);

        var kits = await query.ToListAsync(cancellationToken);

        if (kits.Count == 0)
            return Result.Success<IReadOnlyList<KitInstanceDto>>([]);

        var dtos = await KitReader.ToDtosAsync(dbContext, clock, kits, cancellationToken);

        if (request.ExpiringOnly)
            dtos = dtos.Where(d => d.IsExpiringSoon).ToList();

        return Result.Success<IReadOnlyList<KitInstanceDto>>(dtos);
    }
}

/// <summary>Shared reads so the board, the assemble/reconcile commands and the expiry sweep describe a kit the same way.</summary>
internal static class KitReader
{
    internal static async Task<IReadOnlyDictionary<Guid, (string Code, string GenericName, bool IsControlled, bool IsHighAlert, Guid ItemId)>> ProductsAsync(
        IApplicationDbContext dbContext, IReadOnlyList<Guid> productIds, CancellationToken cancellationToken)
    {
        var rows = await (
            from product in dbContext.MedicationProducts.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
            where productIds.Contains(product.Id)
            select new { product.Id, product.Code, concept.GenericNameEn, concept.IsControlled, concept.IsHighAlert, product.InventoryItemId })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(
            r => r.Id,
            r => (r.Code, r.GenericNameEn, r.IsControlled, r.IsHighAlert, r.InventoryItemId));
    }

    internal static async Task<List<KitInstanceDto>> ToDtosAsync(
        IApplicationDbContext dbContext, IDateTimeProvider clock, IReadOnlyList<MedicationKit> kits, CancellationToken cancellationToken)
    {
        var templateIds = kits.Select(k => k.KitTemplateId).Distinct().ToList();
        var templates = await dbContext.MedicationKitTemplates.AsNoTracking()
            .Where(t => templateIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, cancellationToken);

        var locationIds = kits.Select(k => k.PharmacyLocationId).Distinct().ToList();
        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var wardIds = kits.Select(k => k.WardId).OfType<Guid>().Distinct().ToList();
        var wards = await dbContext.Wards.AsNoTracking()
            .Where(w => wardIds.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.NameEn, cancellationToken);

        var productIds = kits.SelectMany(k => k.Components).Select(c => c.MedicationProductId).Distinct().ToList();
        var products = await ProductsAsync(dbContext, productIds, cancellationToken);

        var userIds = kits
            .SelectMany(k => new[] { k.SealedByUserId, k.SealBrokenByUserId, k.ReconciledByUserId, k.ReconciliationWitnessUserId })
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        var patientIds = kits.Select(k => k.PatientId).OfType<Guid>().Distinct().ToList();
        var patients = await dbContext.Patients.AsNoTracking()
            .Where(p => patientIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name.FullName, cancellationToken);

        var asOf = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        return kits
            .OrderBy(k => k.Code)
            .Select(kit =>
            {
                var template = templates.GetValueOrDefault(kit.KitTemplateId);
                var warningDays = template?.ExpiryWarningDays ?? MedicationKitTemplate.DefaultExpiryWarningDays;

                return new KitInstanceDto(
                    kit.Id,
                    kit.KitTemplateId,
                    template?.Code ?? string.Empty,
                    template?.NameEn ?? string.Empty,
                    template?.Kind ?? MedicationKitKind.EmergencyCart,
                    kit.Code,
                    kit.PharmacyLocationId,
                    locations.GetValueOrDefault(kit.PharmacyLocationId) ?? string.Empty,
                    kit.WardId,
                    kit.WardId is { } wardId ? wards.GetValueOrDefault(wardId) : null,
                    kit.LocationNote,
                    kit.Status,
                    kit.SealNumber,
                    kit.SealedAt,
                    kit.SealedByUserId is { } sealedBy ? users.GetValueOrDefault(sealedBy) : null,
                    kit.CycleCount,
                    kit.EarliestComponentExpiry,
                    kit.IsExpiringWithin(warningDays, asOf),
                    warningDays,
                    kit.RequiresWitness,
                    kit.SealBrokenAt,
                    kit.SealBrokenByUserId is { } brokenBy ? users.GetValueOrDefault(brokenBy) : null,
                    kit.PatientId,
                    kit.PatientId is { } patientId ? patients.GetValueOrDefault(patientId) : null,
                    kit.ProcedureReference,
                    kit.UseReason,
                    kit.ReconciledAt,
                    kit.ReconciledByUserId is { } reconciledBy ? users.GetValueOrDefault(reconciledBy) : null,
                    kit.ReconciliationWitnessUserId is { } witness ? users.GetValueOrDefault(witness) : null,
                    kit.Components
                        .OrderBy(c => c.ExpiryDate ?? DateOnly.MaxValue)
                        .Select(component =>
                        {
                            var product = products.GetValueOrDefault(component.MedicationProductId);

                            return new KitComponentDto(
                                component.Id,
                                component.MedicationProductId,
                                product.Code ?? string.Empty,
                                product.GenericName ?? string.Empty,
                                component.InventoryItemId,
                                component.Quantity,
                                component.StockLotId,
                                component.LotNumber,
                                component.ExpiryDate,
                                component.UsedQuantity,
                                component.ReturnedQuantity,
                                component.RemainingQuantity,
                                component.RequiresWitness);
                        })
                        .ToList());
            })
            .ToList();
    }
}
