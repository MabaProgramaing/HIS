using FluentValidation;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Pharmacy.Acceptance;

// ---- DTOs ----------------------------------------------------------------------------------------

/// <summary>One received medication lot waiting on (or decided by) a pharmacist (spec §11; HIS-077).</summary>
public sealed record PharmaceuticalAcceptanceDto(
    Guid Id,
    Guid GoodsReceiptId,
    string GoodsReceiptNumber,
    Guid GoodsReceiptLineId,
    Guid InventoryItemId,
    string ItemCode,
    string ItemName,
    Guid WarehouseId,
    string WarehouseName,
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    Guid MedicationProductId,
    string ProductCode,
    string BrandNameEn,
    Guid MedicationConceptId,
    string MedicationGenericName,
    bool IsControlled,
    bool IsHighAlert,
    decimal ReceivedQuantity,
    Guid? ExpectedManufacturerId,
    string? ExpectedManufacturerName,
    Guid? ReceivedManufacturerId,
    string? ReceivedManufacturerName,
    bool ManufacturerMatches,
    bool RequiresColdChainEvidence,
    bool RequiresCertificateOfAnalysis,
    PharmaceuticalAcceptanceOutcome Outcome,
    bool ManufacturerApproved,
    bool ColdChainEvidenceSeen,
    bool CertificateOfAnalysisSeen,
    bool LotAndExpiryLegible,
    Guid? RejectionReasonItemId,
    string? RejectionReasonName,
    string? Comments,
    Guid? DecidedByUserId,
    string? DecidedByName,
    DateTimeOffset? DecidedAt,
    Guid? QuarantineTransactionId,
    DateTimeOffset RaisedAt);

public sealed record PharmaceuticalAcceptancePolicyDto(
    Guid? Id,
    Guid? FacilityId,
    PharmaceuticalAcceptanceScope Scope,
    bool RequireColdChainEvidence,
    bool RequireCertificateOfAnalysis,
    string Source);

// ---- Policy --------------------------------------------------------------------------------------

/// <summary>
/// The acceptance policy in force for a facility: its own row, else the enterprise row, else the
/// built-in default. The same three-step resolution as the lot-selection and reservation policies,
/// so a facility overrides one setting without copying the others.
/// </summary>
public interface IPharmaceuticalAcceptancePolicyResolver
{
    Task<(PharmaceuticalAcceptanceScope Scope, bool RequireColdChainEvidence, bool RequireCertificateOfAnalysis)> ResolveAsync(
        Guid? facilityId, CancellationToken cancellationToken);
}

public sealed class PharmaceuticalAcceptancePolicyResolver(IApplicationDbContext dbContext)
    : IPharmaceuticalAcceptancePolicyResolver
{
    public async Task<(PharmaceuticalAcceptanceScope Scope, bool RequireColdChainEvidence, bool RequireCertificateOfAnalysis)> ResolveAsync(
        Guid? facilityId, CancellationToken cancellationToken)
    {
        var policies = await dbContext.PharmaceuticalAcceptancePolicies.AsNoTracking()
            .Where(p => p.IsActive && (p.FacilityId == facilityId || p.FacilityId == null))
            .ToListAsync(cancellationToken);

        var policy = policies.FirstOrDefault(p => p.FacilityId == facilityId && facilityId is not null)
                     ?? policies.FirstOrDefault(p => p.FacilityId == null);

        return policy is null
            ? PharmaceuticalAcceptancePolicy.BuiltIn
            : (policy.Scope, policy.RequireColdChainEvidence, policy.RequireCertificateOfAnalysis);
    }
}
[CrossFacilityByDesign(
    "FacilityId selects WHOSE policy to read, not which rows of a shared list to show. A pharmacist opening another site's configuration is doing configuration, gated by the same permission as the save alongside it.")]

public sealed record GetPharmaceuticalAcceptancePolicyQuery(Guid? FacilityId = null)
    : IQuery<Result<PharmaceuticalAcceptancePolicyDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:acceptance:read";
}

public sealed class GetPharmaceuticalAcceptancePolicyQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPharmaceuticalAcceptancePolicyQuery, Result<PharmaceuticalAcceptancePolicyDto>>
{
    public async Task<Result<PharmaceuticalAcceptancePolicyDto>> Handle(
        GetPharmaceuticalAcceptancePolicyQuery request, CancellationToken cancellationToken)
    {
        var policies = await dbContext.PharmaceuticalAcceptancePolicies.AsNoTracking()
            .Where(p => p.IsActive && (p.FacilityId == request.FacilityId || p.FacilityId == null))
            .ToListAsync(cancellationToken);

        var own = policies.FirstOrDefault(p => p.FacilityId == request.FacilityId && request.FacilityId is not null);
        var enterprise = policies.FirstOrDefault(p => p.FacilityId == null);
        var policy = own ?? enterprise;

        if (policy is null)
        {
            var (scope, coldChain, coa) = PharmaceuticalAcceptancePolicy.BuiltIn;

            return Result.Success(new PharmaceuticalAcceptancePolicyDto(null, request.FacilityId, scope, coldChain, coa, "BuiltIn"));
        }

        return Result.Success(new PharmaceuticalAcceptancePolicyDto(
            policy.Id,
            policy.FacilityId,
            policy.Scope,
            policy.RequireColdChainEvidence,
            policy.RequireCertificateOfAnalysis,
            own is not null ? "Facility" : "Enterprise"));
    }
}
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record SavePharmaceuticalAcceptancePolicyCommand(
    Guid? FacilityId,
    PharmaceuticalAcceptanceScope Scope,
    bool RequireColdChainEvidence,
    bool RequireCertificateOfAnalysis) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:acceptance:govern";

    public string EntityName => "PharmaceuticalAcceptancePolicy";
}

public sealed class SavePharmaceuticalAcceptancePolicyCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SavePharmaceuticalAcceptancePolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SavePharmaceuticalAcceptancePolicyCommand request, CancellationToken cancellationToken)
    {
        var existing = await dbContext.PharmaceuticalAcceptancePolicies
            .FirstOrDefaultAsync(p => p.FacilityId == request.FacilityId, cancellationToken);

        try
        {
            if (existing is null)
            {
                var policy = PharmaceuticalAcceptancePolicy.Create(
                    request.FacilityId, request.Scope, request.RequireColdChainEvidence, request.RequireCertificateOfAnalysis);

                dbContext.PharmaceuticalAcceptancePolicies.Add(policy);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(policy.Id);
            }

            existing.Update(request.Scope, request.RequireColdChainEvidence, request.RequireCertificateOfAnalysis);
            existing.Activate();
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(existing.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PharmaceuticalAcceptancePolicy.Invalid", ex.Message));
        }
    }
}

// ---- Raising the rows when goods arrive ------------------------------------------------------------

/// <summary>
/// Raises a pending acceptance for every medication line of a posted goods receipt that the facility's
/// policy covers (spec §11; HIS-077).
///
/// It listens to the integration event rather than hooking the receipt command: receiving is
/// Inventory's, and a pharmacy that cannot keep up must not be able to fail someone else's receipt.
/// A failure here is logged, and the lines it did not raise simply never gate anything — which is why
/// the acceptance page shows what it is gating rather than promising completeness it cannot have.
/// </summary>
public sealed class GoodsReceivedPharmaceuticalAcceptanceProjector(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    IPharmaceuticalAcceptancePolicyResolver policyResolver,
    ILogger<GoodsReceivedPharmaceuticalAcceptanceProjector> logger)
    : INotificationHandler<IntegrationEventNotification>
{
    public async Task Handle(IntegrationEventNotification notification, CancellationToken cancellationToken)
    {
        if (notification.Event.EventType != InventoryEventTypes.GoodsReceived)
            return;

        if (!notification.Event.Payload.TryGetValue("goodsReceiptId", out var text) || !Guid.TryParse(text, out var receiptId))
            return;

        try
        {
            var raised = await RaiseAsync(dbContext, policyResolver, receiptId, cancellationToken);

            if (raised > 0)
                await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Pharmaceutical acceptance rows could not be raised for goods receipt {GoodsReceiptId}; those lots are not gated by pharmacy.",
                receiptId);
        }
    }

    /// <summary>Shared with the command that re-raises a receipt by hand, so both produce identical rows.</summary>
    public static async Task<int> RaiseAsync(
        IApplicationDbContext dbContext,
        IPharmaceuticalAcceptancePolicyResolver policyResolver,
        Guid goodsReceiptId,
        CancellationToken cancellationToken)
    {
        var receipt = await dbContext.GoodsReceipts.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == goodsReceiptId, cancellationToken);

        if (receipt is null)
            return 0;

        var lines = await dbContext.GoodsReceiptLines.AsNoTracking()
            .Where(l => l.GoodsReceiptId == goodsReceiptId)
            .ToListAsync(cancellationToken);

        if (lines.Count == 0)
            return 0;

        var itemIds = lines.Select(l => l.ItemId).Distinct().ToList();

        // Only items the pharmacy actually dispenses: a medication product is what makes a received
        // carton a medication, not the item category.
        var products = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.IsActive && itemIds.Contains(p.InventoryItemId))
            .ToListAsync(cancellationToken);

        if (products.Count == 0)
            return 0;

        var conceptIds = products.Select(p => p.MedicationConceptId).Distinct().ToList();
        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var facilityId = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == receipt.WarehouseId)
            .Select(w => w.FacilityId)
            .FirstOrDefaultAsync(cancellationToken);

        var (scope, requireColdChain, requireCoa) = await policyResolver.ResolveAsync(facilityId, cancellationToken);

        if (scope is PharmaceuticalAcceptanceScope.None)
            return 0;

        var lineIds = lines.Select(l => l.Id).ToList();

        var already = await dbContext.PharmaceuticalAcceptances.AsNoTracking()
            .Where(a => lineIds.Contains(a.GoodsReceiptLineId))
            .Select(a => a.GoodsReceiptLineId)
            .ToListAsync(cancellationToken);

        var existing = already.ToHashSet();
        var raised = 0;

        foreach (var line in lines)
        {
            if (existing.Contains(line.Id))
                continue;

            // One product per item: the pharmacy's preferred one where it exists, so the expected
            // manufacturer is the one the pharmacy actually approved (HIS-076).
            var product = products
                .Where(p => p.InventoryItemId == line.ItemId)
                .OrderByDescending(p => p.IsPreferred)
                .FirstOrDefault();

            if (product is null)
                continue;

            var concept = concepts.GetValueOrDefault(product.MedicationConceptId);

            if (concept is null)
                continue;

            if (!PharmaceuticalAcceptancePolicy.Applies(scope, concept.IsControlled, concept.IsHighAlert, concept.RequiresRefrigeration))
                continue;

            var quantity = line.Quantity + (line.BonusQuantity ?? 0m);

            if (quantity <= 0)
                continue;

            dbContext.PharmaceuticalAcceptances.Add(PharmaceuticalAcceptance.Raise(
                receipt.Id,
                line.Id,
                line.ItemId,
                receipt.WarehouseId,
                product.Id,
                concept.Id,
                quantity,
                line.StockLotId,
                line.LotNumber,
                line.ExpiryDate,
                product.ManufacturerId,
                line.ManufacturerId,
                requireColdChain && concept.RequiresRefrigeration,
                requireCoa));

            raised++;
        }

        return raised;
    }
}

// ---- Reading -----------------------------------------------------------------------------------

public sealed record PharmaceuticalAcceptancesQuery(
    Guid? WarehouseId = null,
    Guid? GoodsReceiptId = null,
    bool PendingOnly = true,
    int Limit = 200)
    : IQuery<Result<IReadOnlyList<PharmaceuticalAcceptanceDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:acceptance:read";
}

public sealed class PharmaceuticalAcceptancesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<PharmaceuticalAcceptancesQuery, Result<IReadOnlyList<PharmaceuticalAcceptanceDto>>>
{
    public async Task<Result<IReadOnlyList<PharmaceuticalAcceptanceDto>>> Handle(
        PharmaceuticalAcceptancesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PharmaceuticalAcceptances.AsNoTracking();

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(a => a.WarehouseId == warehouseId);

        if (request.GoodsReceiptId is { } receiptId)
            query = query.Where(a => a.GoodsReceiptId == receiptId);

        if (request.PendingOnly)
            query = query.Where(a => a.Outcome == PharmaceuticalAcceptanceOutcome.Pending);

        var rows = await (
            from acceptance in query
            join receipt in dbContext.GoodsReceipts.AsNoTracking() on acceptance.GoodsReceiptId equals receipt.Id
            join item in dbContext.Items.AsNoTracking() on acceptance.InventoryItemId equals item.Id
            join warehouse in dbContext.Warehouses.AsNoTracking() on acceptance.WarehouseId equals warehouse.Id
            join product in dbContext.MedicationProducts.AsNoTracking() on acceptance.MedicationProductId equals product.Id
            join concept in dbContext.MedicationConcepts.AsNoTracking() on acceptance.MedicationConceptId equals concept.Id
            select new Row(acceptance, receipt.Number, item.Code, item.Name, warehouse.Name, product, concept))
            .Take(request.Limit <= 0 ? 200 : request.Limit)
            .ToListAsync(cancellationToken);

        var manufacturerIds = rows
            .SelectMany(r => new[] { r.Acceptance.ExpectedManufacturerId, r.Acceptance.ReceivedManufacturerId })
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var manufacturers = await dbContext.Manufacturers.AsNoTracking()
            .Where(m => manufacturerIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.Name, cancellationToken);

        var reasonIds = rows.Select(r => r.Acceptance.RejectionReasonItemId).OfType<Guid>().Distinct().ToList();
        var reasons = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => reasonIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        var userIds = rows.Select(r => r.Acceptance.DecidedByUserId).OfType<Guid>().Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        // Oldest first: a lot that has been waiting since Tuesday is the one holding up a ward.
        var dtos = rows
            .OrderBy(r => r.Acceptance.CreatedAt)
            .Select(r => ToDto(r, manufacturers, reasons, users))
            .ToList();

        return Result.Success<IReadOnlyList<PharmaceuticalAcceptanceDto>>(dtos);
    }

    private sealed record Row(
        PharmaceuticalAcceptance Acceptance,
        string ReceiptNumber,
        string ItemCode,
        string ItemName,
        string WarehouseName,
        MedicationProduct Product,
        MedicationConcept Concept);

    private static PharmaceuticalAcceptanceDto ToDto(
        Row row,
        IReadOnlyDictionary<Guid, string> manufacturers,
        IReadOnlyDictionary<Guid, string> reasons,
        IReadOnlyDictionary<Guid, string> users)
    {
        var a = row.Acceptance;

        return new PharmaceuticalAcceptanceDto(
            a.Id,
            a.GoodsReceiptId,
            row.ReceiptNumber,
            a.GoodsReceiptLineId,
            a.InventoryItemId,
            row.ItemCode,
            row.ItemName,
            a.WarehouseId,
            row.WarehouseName,
            a.StockLotId,
            a.LotNumber,
            a.ExpiryDate,
            a.MedicationProductId,
            row.Product.Code,
            row.Product.BrandNameEn,
            a.MedicationConceptId,
            row.Concept.GenericNameEn,
            row.Concept.IsControlled,
            row.Concept.IsHighAlert,
            a.ReceivedQuantity,
            a.ExpectedManufacturerId,
            a.ExpectedManufacturerId is { } expected ? manufacturers.GetValueOrDefault(expected) : null,
            a.ReceivedManufacturerId,
            a.ReceivedManufacturerId is { } received ? manufacturers.GetValueOrDefault(received) : null,
            // No approved manufacturer recorded means nothing to contradict, not a mismatch.
            a.ExpectedManufacturerId is null || a.ExpectedManufacturerId == a.ReceivedManufacturerId,
            a.RequiresColdChainEvidence,
            a.RequiresCertificateOfAnalysis,
            a.Outcome,
            a.ManufacturerApproved,
            a.ColdChainEvidenceSeen,
            a.CertificateOfAnalysisSeen,
            a.LotAndExpiryLegible,
            a.RejectionReasonItemId,
            a.RejectionReasonItemId is { } reasonId ? reasons.GetValueOrDefault(reasonId) : null,
            a.Comments,
            a.DecidedByUserId,
            a.DecidedByUserId is { } userId ? users.GetValueOrDefault(userId) : null,
            a.DecidedAt,
            a.QuarantineTransactionId,
            a.CreatedAt);
    }
}

// ---- Deciding ------------------------------------------------------------------------------------

public sealed record RecordPharmaceuticalAcceptanceCommand(
    Guid AcceptanceId,
    bool Accept,
    bool ManufacturerApproved,
    bool ColdChainEvidenceSeen,
    bool CertificateOfAnalysisSeen,
    bool LotAndExpiryLegible,
    Guid? RejectionReasonItemId = null,
    string? Comments = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:acceptance:record";

    public string EntityName => "PharmaceuticalAcceptance";
}

public sealed class RecordPharmaceuticalAcceptanceCommandValidator : AbstractValidator<RecordPharmaceuticalAcceptanceCommand>
{
    public RecordPharmaceuticalAcceptanceCommandValidator()
    {
        RuleFor(x => x.AcceptanceId).NotEmpty();
        RuleFor(x => x.RejectionReasonItemId).NotEmpty().When(x => !x.Accept)
            .WithMessage("A rejection needs a coded reason.");
        RuleFor(x => x.Comments).MaximumLength(1000);
    }
}

/// <summary>
/// The pharmacist's decision (spec §11; HIS-077). Accepting records the checks and lets the lot be
/// dispensed. Rejecting records them too — "manufacturer not approved" is precisely the fact worth
/// keeping — and asks Inventory to quarantine what is left of the lot, because stock a pharmacist has
/// refused should not be available to anyone. Releasing it again is Inventory's own command under its
/// own permission: undoing a quality hold is not something the module that raised it should do alone.
/// </summary>
public sealed class RecordPharmaceuticalAcceptanceCommandHandler(
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IDateTimeProvider clock,
    ILogger<RecordPharmaceuticalAcceptanceCommandHandler> logger)
    : IRequestHandler<RecordPharmaceuticalAcceptanceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordPharmaceuticalAcceptanceCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Validation("PharmaceuticalAcceptance.NoUser", "A decision must be recorded by a signed-in user."));

        var acceptance = await dbContext.PharmaceuticalAcceptances
            .FirstOrDefaultAsync(a => a.Id == request.AcceptanceId, cancellationToken);

        if (acceptance is null)
            return Result.Failure<Guid>(Error.NotFound("PharmaceuticalAcceptance.NotFound", "That acceptance no longer exists."));

        if (!acceptance.IsPending)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "PharmaceuticalAcceptance.AlreadyDecided",
                $"That lot was already {acceptance.Outcome.ToString().ToLowerInvariant()}."));
        }

        var now = clock.UtcNow;

        try
        {
            if (request.Accept)
            {
                acceptance.Accept(
                    request.ManufacturerApproved, request.ColdChainEvidenceSeen, request.CertificateOfAnalysisSeen,
                    request.LotAndExpiryLegible, userId, now, request.Comments);
            }
            else
            {
                acceptance.Reject(
                    request.RejectionReasonItemId!.Value, request.ManufacturerApproved, request.ColdChainEvidenceSeen,
                    request.CertificateOfAnalysisSeen, request.LotAndExpiryLegible, userId, now, request.Comments);
            }
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PharmaceuticalAcceptance.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PharmaceuticalAcceptance.ChecksIncomplete", ex.Message));
        }

        if (!request.Accept)
        {
            var quarantine = await stockGateway.QuarantineAsync(
                new StockQuarantineRequest(
                    acceptance.InventoryItemId,
                    acceptance.WarehouseId,
                    acceptance.ReceivedQuantity,
                    "PHARMACEUTICAL_ACCEPTANCE_REJECTED",
                    acceptance.StockLotId,
                    ReferenceNumber: acceptance.LotNumber),
                cancellationToken);

            if (quarantine.IsSuccess)
            {
                acceptance.AttachQuarantine(quarantine.Value);
            }
            else
            {
                // The refusal itself stands and still blocks dispensing; what could not be done is the
                // ledger hold, and saying so is more useful than failing the decision the pharmacist made.
                logger.LogWarning(
                    "Lot {LotNumber} was rejected but could not be quarantined: {Code} {Message}",
                    acceptance.LotNumber,
                    quarantine.FirstError.Code,
                    quarantine.FirstError.Message);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(acceptance.Id);
    }
}

// ---- The gate the rest of the pharmacy reads ------------------------------------------------------

/// <summary>
/// Which lots a pharmacist has not accepted (HIS-077). Read by lot selection (HIS-073) and by the
/// availability panel, so one rule answers "may this lot be dispensed" everywhere.
/// </summary>
public interface IPharmaceuticalAcceptanceGate
{
    /// <summary>The subset of <paramref name="stockLotIds"/> that must not be dispensed: pending or rejected.</summary>
    Task<IReadOnlySet<Guid>> BlockedLotsAsync(IReadOnlyCollection<Guid> stockLotIds, CancellationToken cancellationToken);
}

public sealed class PharmaceuticalAcceptanceGate(IApplicationDbContext dbContext) : IPharmaceuticalAcceptanceGate
{
    public async Task<IReadOnlySet<Guid>> BlockedLotsAsync(IReadOnlyCollection<Guid> stockLotIds, CancellationToken cancellationToken)
    {
        if (stockLotIds.Count == 0)
            return new HashSet<Guid>();

        var ids = stockLotIds.Distinct().ToList();

        var blocked = await dbContext.PharmaceuticalAcceptances.AsNoTracking()
            .Where(a => a.StockLotId != null
                        && ids.Contains(a.StockLotId!.Value)
                        && a.Outcome != PharmaceuticalAcceptanceOutcome.Accepted)
            .Select(a => a.StockLotId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        return blocked.ToHashSet();
    }
}
