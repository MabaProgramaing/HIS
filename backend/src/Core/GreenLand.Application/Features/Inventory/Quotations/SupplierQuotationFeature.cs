using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Quotations;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record SupplierQuotationLineDto(
    Guid Id, Guid RfqLineId, Guid ItemId, string ItemCode, decimal Quantity, decimal UnitPrice,
    decimal LineTotal, bool IsAvailable, string AwardState, string? AwardRationale, string? Notes);

public sealed record SupplierQuotationDto(
    Guid Id, string Number, Guid RequestForQuotationId, int RfqVersion, Guid SupplierId, string SupplierName,
    string Status, string Currency, DateOnly? ValidFrom, DateOnly? ValidUntil, int? LeadTimeDays,
    string? PaymentTerms, string? DeliveryTerms, decimal? TaxPercent, decimal? DiscountPercent,
    string? SupplierReference, decimal GrossTotal, decimal NetTotal, bool IsExpired, bool IsStaleVersion,
    DateTimeOffset CreatedAt, IReadOnlyList<SupplierQuotationLineDto> Lines);

public sealed record CaptureQuotationLineInput(Guid RfqLineId, Guid ItemId, decimal Quantity, decimal UnitPrice, bool IsAvailable, string? Notes);

/// <summary>One supplier's offer for a single RFQ line, for the side-by-side comparison grid (spec §6.4).</summary>
public sealed record QuotationComparisonCellDto(
    Guid QuotationId, string QuotationNumber, Guid SupplierId, string SupplierName, Guid? QuotationLineId,
    decimal? UnitPrice, decimal? LineTotal, bool IsAvailable, int? LeadTimeDays, string Currency,
    bool IsExpired, bool IsStaleVersion, string AwardState, decimal? OnTimeDeliveryRate, int PriorReceiptCount);

public sealed record QuotationComparisonRowDto(
    Guid RfqLineId, Guid ItemId, string ItemCode, string ItemName, decimal Quantity,
    IReadOnlyList<QuotationComparisonCellDto> Offers);

public sealed record QuotationComparisonDto(
    Guid RequestForQuotationId, string RfqNumber, int RfqVersion, string RfqStatus,
    IReadOnlyList<QuotationComparisonRowDto> Rows);

// ---- Capture ---------------------------------------------------------------------------------

public sealed record CaptureSupplierQuotationCommand(
    Guid RequestForQuotationId, Guid SupplierId, string Currency, DateOnly? ValidFrom, DateOnly? ValidUntil,
    int? LeadTimeDays, string? PaymentTerms, string? DeliveryTerms, decimal? TaxPercent, decimal? DiscountPercent,
    string? SupplierReference, IReadOnlyList<CaptureQuotationLineInput> Lines)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:quotations:write";

    public string EntityName => "SupplierQuotation";

    public string? Summary => $"Quotation captured from supplier {SupplierId} for RFQ {RequestForQuotationId}";
}

public sealed class CaptureSupplierQuotationCommandValidator : AbstractValidator<CaptureSupplierQuotationCommand>
{
    public CaptureSupplierQuotationCommandValidator()
    {
        RuleFor(x => x.RequestForQuotationId).NotEmpty();
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.LeadTimeDays).GreaterThanOrEqualTo(0).When(x => x.LeadTimeDays.HasValue);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(x => x.RfqLineId).NotEmpty();
            l.RuleFor(x => x.ItemId).NotEmpty();
            l.RuleFor(x => x.Quantity).GreaterThan(0);
            l.RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        });
    }
}

public sealed class CaptureSupplierQuotationCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CaptureSupplierQuotationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CaptureSupplierQuotationCommand request, CancellationToken cancellationToken)
    {
        var rfq = await dbContext.RequestsForQuotation
            .Include(r => r.Lines)
            .Include(r => r.Invitations)
            .FirstOrDefaultAsync(r => r.Id == request.RequestForQuotationId, cancellationToken);
        if (rfq is null)
            return Result.Failure<Guid>(Error.NotFound("Rfq.NotFound", $"RFQ '{request.RequestForQuotationId}' was not found."));

        if (rfq.Status is RfqStatus.Draft)
            return Result.Failure<Guid>(Error.Validation("Quotation.RfqNotSent", "The RFQ has not been sent yet."));

        if (rfq.Invitations.All(i => i.SupplierId != request.SupplierId))
            return Result.Failure<Guid>(Error.Validation("Quotation.SupplierNotInvited", "That supplier was not invited to this RFQ."));

        var rfqLineIds = rfq.Lines.Select(l => l.Id).ToHashSet();
        if (request.Lines.Any(l => !rfqLineIds.Contains(l.RfqLineId)))
            return Result.Failure<Guid>(Error.Validation("Quotation.InvalidRfqLine", "One or more quoted lines do not belong to this RFQ."));

        var number = await documentNumberGenerator.GenerateAsync("QUO", cancellationToken);

        SupplierQuotation quotation;
        try
        {
            quotation = SupplierQuotation.Create(
                _ => number, rfq.Id, rfq.Version, request.SupplierId, request.Currency, request.ValidFrom,
                request.ValidUntil, request.LeadTimeDays, request.PaymentTerms, request.DeliveryTerms,
                request.TaxPercent, request.DiscountPercent, request.SupplierReference);

            foreach (var line in request.Lines)
                quotation.AddLine(line.RfqLineId, line.ItemId, line.Quantity, line.UnitPrice, line.IsAvailable, line.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Quotation.Invalid", ex.Message));
        }

        rfq.RecordInvitationResponse(request.SupplierId, RfqInvitationResponse.Responded);

        await unitOfWork.Repository<SupplierQuotation>().AddAsync(quotation, cancellationToken);
        unitOfWork.Repository<RequestForQuotation>().Update(rfq);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(quotation.Id);
    }
}

// ---- Award -----------------------------------------------------------------------------------

public sealed record AwardQuotationLineInput(Guid QuotationLineId, string? Rationale);

/// <summary>
/// Awards specific quotation lines (spec §6.4). Split sourcing is normal — this command awards the
/// named lines on one quotation and, for each RFQ line it covers, declines the competing lines on
/// every other quotation with the recorded reason. Awarding an expired quotation is refused unless
/// the caller both asks for the exception and holds <c>inventory:quotations:award-expired</c>.
/// </summary>
public sealed record AwardQuotationLinesCommand(
    Guid QuotationId, IReadOnlyList<AwardQuotationLineInput> Lines, string? NotAwardedReason, bool AllowExpired = false)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IAuditSummaryProvider
{
    public string PermissionCode => "inventory:quotations:award";

    public string EntityName => "SupplierQuotation";

    public string? EntityId => QuotationId.ToString();

    public string? Summary => $"{Lines.Count} line(s) awarded on quotation {QuotationId}";

    /// <summary>The award as it stands after this command: the lines now awarded and what they are worth.</summary>
    public async Task<string?> SummarizeAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        var quotation = await dbContext.SupplierQuotations.AsNoTracking()
            .Where(q => q.Id == QuotationId)
            .Select(q => new
            {
                q.Number,
                q.Currency,
                Awarded = q.Lines.Where(l => l.AwardState == QuotationLineAwardState.Awarded).Select(l => new { l.Quantity, l.UnitPrice }).ToList(),
                SupplierName = dbContext.Suppliers.Where(s => s.Id == q.SupplierId).Select(s => s.Name).FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        return quotation is null
            ? null
            : $"Quotation {quotation.Number} from {quotation.SupplierName ?? "unknown supplier"}: {Lines.Count} line(s) awarded now, {quotation.Awarded.Count} awarded in total worth {quotation.Awarded.Sum(l => l.Quantity * l.UnitPrice):0.00} {quotation.Currency}".TrimEnd();
    }
}

public sealed class AwardQuotationLinesCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AwardQuotationLinesCommand, Result>
{
    public async Task<Result> Handle(AwardQuotationLinesCommand request, CancellationToken cancellationToken)
    {
        if (request.Lines.Count == 0)
            return Result.Failure(Error.Validation("Quotation.NoLinesToAward", "No lines were selected to award."));

        var quotation = await dbContext.SupplierQuotations
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(q => q.Id == request.QuotationId, cancellationToken);
        if (quotation is null)
            return Result.Failure(Error.NotFound("Quotation.NotFound", $"Quotation '{request.QuotationId}' was not found."));

        var asOf = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        // Asking for the exception is not enough — the override is a separate grant (spec §6.4).
        var allowExpired = request.AllowExpired && currentUser.HasPermission("inventory:quotations:award-expired");
        if (request.AllowExpired && !allowExpired)
            return Result.Failure(Error.Forbidden(
                "Quotation.ExpiredOverrideNotPermitted",
                "Awarding an expired quotation requires the 'inventory:quotations:award-expired' permission."));

        try
        {
            foreach (var line in request.Lines)
                quotation.AwardLine(line.QuotationLineId, line.Rationale, asOf, allowExpired);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("Quotation.CannotAward", ex.Message));
        }

        // Each awarded RFQ line is now sourced, so the same line on every competing quotation is
        // explicitly declined with a reason rather than left silently pending (spec §6.4).
        var awardedRfqLineIds = quotation.Lines
            .Where(l => request.Lines.Any(a => a.QuotationLineId == l.Id))
            .Select(l => l.RfqLineId)
            .ToHashSet();

        var competitors = await dbContext.SupplierQuotations
            .Include(q => q.Lines)
            .Where(q => q.RequestForQuotationId == quotation.RequestForQuotationId && q.Id != quotation.Id)
            .ToListAsync(cancellationToken);

        foreach (var competitor in competitors)
        {
            var losingLines = competitor.Lines
                .Where(l => awardedRfqLineIds.Contains(l.RfqLineId) && l.AwardState == QuotationLineAwardState.Pending)
                .ToList();

            if (losingLines.Count == 0)
                continue;

            foreach (var losing in losingLines)
                competitor.DeclineLine(losing.Id, request.NotAwardedReason);

            unitOfWork.Repository<SupplierQuotation>().Update(competitor);
        }

        var rfq = await dbContext.RequestsForQuotation
            .Include(r => r.Lines)
            .Include(r => r.Invitations)
            .FirstOrDefaultAsync(r => r.Id == quotation.RequestForQuotationId, cancellationToken);
        if (rfq is not null && rfq.Status is RfqStatus.Sent or RfqStatus.Closed)
        {
            rfq.MarkAwarded();
            unitOfWork.Repository<RequestForQuotation>().Update(rfq);
        }

        unitOfWork.Repository<SupplierQuotation>().Update(quotation);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Queries --------------------------------------------------------------------------

public sealed record GetSupplierQuotationByIdQuery(Guid Id) : IQuery<Result<SupplierQuotationDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:quotations:read";
}

public sealed class GetSupplierQuotationByIdQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetSupplierQuotationByIdQuery, Result<SupplierQuotationDto>>
{
    public async Task<Result<SupplierQuotationDto>> Handle(GetSupplierQuotationByIdQuery request, CancellationToken cancellationToken)
    {
        var quotation = await dbContext.SupplierQuotations.AsNoTracking()
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(q => q.Id == request.Id, cancellationToken);
        if (quotation is null)
            return Result.Failure<SupplierQuotationDto>(Error.NotFound("Quotation.NotFound", $"Quotation '{request.Id}' was not found."));

        var supplierName = await dbContext.Suppliers.AsNoTracking()
            .Where(s => s.Id == quotation.SupplierId).Select(s => s.Name).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        var rfqVersion = await dbContext.RequestsForQuotation.AsNoTracking()
            .Where(r => r.Id == quotation.RequestForQuotationId).Select(r => r.Version).FirstOrDefaultAsync(cancellationToken);

        var itemIds = quotation.Lines.Select(l => l.ItemId).ToList();
        var itemCodes = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var asOf = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var lines = quotation.Lines
            .Select(l => new SupplierQuotationLineDto(
                l.Id, l.RfqLineId, l.ItemId, itemCodes.GetValueOrDefault(l.ItemId, string.Empty),
                l.Quantity, l.UnitPrice, l.LineTotal, l.IsAvailable, l.AwardState.ToString(), l.AwardRationale, l.Notes))
            .ToList();

        return Result.Success(new SupplierQuotationDto(
            quotation.Id, quotation.Number, quotation.RequestForQuotationId, quotation.RfqVersion,
            quotation.SupplierId, supplierName, quotation.Status.ToString(), quotation.Currency,
            quotation.ValidFrom, quotation.ValidUntil, quotation.LeadTimeDays, quotation.PaymentTerms,
            quotation.DeliveryTerms, quotation.TaxPercent, quotation.DiscountPercent, quotation.SupplierReference,
            quotation.GrossTotal, quotation.NetTotal, quotation.IsExpiredAsOf(asOf),
            quotation.RfqVersion != rfqVersion, quotation.CreatedAt, lines));
    }
}

public sealed record ListRfqQuotationsQuery(Guid RequestForQuotationId)
    : IQuery<Result<IReadOnlyList<SupplierQuotationDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:quotations:read";
}

public sealed class ListRfqQuotationsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ListRfqQuotationsQuery, Result<IReadOnlyList<SupplierQuotationDto>>>
{
    public async Task<Result<IReadOnlyList<SupplierQuotationDto>>> Handle(ListRfqQuotationsQuery request, CancellationToken cancellationToken)
    {
        var quotations = await dbContext.SupplierQuotations.AsNoTracking()
            .Include(q => q.Lines)
            .Where(q => q.RequestForQuotationId == request.RequestForQuotationId)
            .OrderBy(q => q.Id)
            .ToListAsync(cancellationToken);

        var rfqVersion = await dbContext.RequestsForQuotation.AsNoTracking()
            .Where(r => r.Id == request.RequestForQuotationId).Select(r => r.Version).FirstOrDefaultAsync(cancellationToken);

        var supplierIds = quotations.Select(q => q.SupplierId).Distinct().ToList();
        var supplierNames = await dbContext.Suppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        var itemIds = quotations.SelectMany(q => q.Lines).Select(l => l.ItemId).Distinct().ToList();
        var itemCodes = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var asOf = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var dtos = quotations
            .Select(q => new SupplierQuotationDto(
                q.Id, q.Number, q.RequestForQuotationId, q.RfqVersion, q.SupplierId,
                supplierNames.GetValueOrDefault(q.SupplierId, string.Empty), q.Status.ToString(), q.Currency,
                q.ValidFrom, q.ValidUntil, q.LeadTimeDays, q.PaymentTerms, q.DeliveryTerms, q.TaxPercent,
                q.DiscountPercent, q.SupplierReference, q.GrossTotal, q.NetTotal, q.IsExpiredAsOf(asOf),
                q.RfqVersion != rfqVersion, q.CreatedAt,
                q.Lines.Select(l => new SupplierQuotationLineDto(
                    l.Id, l.RfqLineId, l.ItemId, itemCodes.GetValueOrDefault(l.ItemId, string.Empty),
                    l.Quantity, l.UnitPrice, l.LineTotal, l.IsAvailable, l.AwardState.ToString(),
                    l.AwardRationale, l.Notes)).ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<SupplierQuotationDto>>(dtos);
    }
}

/// <summary>
/// The side-by-side award comparison (spec §6.4): one row per RFQ line, one cell per supplier that
/// quoted it, carrying price, line total, lead time, expiry/stale-version flags, and the supplier's
/// delivery history so a buyer can weigh price against reliability rather than price alone.
/// </summary>
public sealed record GetQuotationComparisonQuery(Guid RequestForQuotationId)
    : IQuery<Result<QuotationComparisonDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:quotations:read";
}

public sealed class GetQuotationComparisonQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetQuotationComparisonQuery, Result<QuotationComparisonDto>>
{
    public async Task<Result<QuotationComparisonDto>> Handle(GetQuotationComparisonQuery request, CancellationToken cancellationToken)
    {
        var rfq = await dbContext.RequestsForQuotation.AsNoTracking()
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.RequestForQuotationId, cancellationToken);
        if (rfq is null)
            return Result.Failure<QuotationComparisonDto>(Error.NotFound("Rfq.NotFound", $"RFQ '{request.RequestForQuotationId}' was not found."));

        var quotations = await dbContext.SupplierQuotations.AsNoTracking()
            .Include(q => q.Lines)
            .Where(q => q.RequestForQuotationId == rfq.Id)
            .OrderBy(q => q.Id)
            .ToListAsync(cancellationToken);

        var supplierIds = quotations.Select(q => q.SupplierId).Distinct().ToList();
        var supplierNames = await dbContext.Suppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        var itemIds = rfq.Lines.Select(l => l.ItemId).Distinct().ToList();
        var items = (await dbContext.Items.AsNoTracking()
                .Where(i => itemIds.Contains(i.Id))
                .Select(i => new { i.Id, i.Code, i.Name })
                .ToListAsync(cancellationToken))
            .ToDictionary(i => i.Id);

        var history = await BuildDeliveryHistoryAsync(dbContext, supplierIds, cancellationToken);
        var asOf = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var rows = rfq.Lines
            .Select(rfqLine =>
            {
                var offers = quotations
                    .Select(q =>
                    {
                        var line = q.Lines.FirstOrDefault(l => l.RfqLineId == rfqLine.Id);
                        var stats = history.GetValueOrDefault(q.SupplierId);
                        return new QuotationComparisonCellDto(
                            q.Id, q.Number, q.SupplierId, supplierNames.GetValueOrDefault(q.SupplierId, string.Empty),
                            line?.Id, line?.UnitPrice, line?.LineTotal, line?.IsAvailable ?? false, q.LeadTimeDays,
                            q.Currency, q.IsExpiredAsOf(asOf), q.RfqVersion != rfq.Version,
                            (line?.AwardState ?? QuotationLineAwardState.Pending).ToString(),
                            stats.OnTimeRate, stats.ReceiptCount);
                    })
                    .Where(o => o.QuotationLineId is not null)
                    .ToList();

                return new QuotationComparisonRowDto(
                    rfqLine.Id, rfqLine.ItemId,
                    items.TryGetValue(rfqLine.ItemId, out var it) ? it.Code : string.Empty,
                    items.TryGetValue(rfqLine.ItemId, out var it2) ? it2.Name : string.Empty,
                    rfqLine.Quantity, offers);
            })
            .ToList();

        return Result.Success(new QuotationComparisonDto(
            rfq.Id, rfq.Number, rfq.Version, rfq.Status.ToString(), rows));
    }

    /// <summary>
    /// Prior trading history per supplier, counted from posted goods receipts against their purchase
    /// orders. The on-time-delivery rate stays null: a purchase order carries no expected-delivery
    /// date until the delivery schedules land in P53, and reporting a reliability percentage with no
    /// promised date to compare against would be fabricated rather than merely incomplete.
    /// </summary>
    private static async Task<Dictionary<Guid, (decimal? OnTimeRate, int ReceiptCount)>> BuildDeliveryHistoryAsync(
        IApplicationDbContext dbContext, IReadOnlyList<Guid> supplierIds, CancellationToken cancellationToken)
    {
        // A COUNT per supplier, not a row per receipt.
        var receiptsBySupplier = await dbContext.GoodsReceipts.AsNoTracking()
            .Join(dbContext.PurchaseOrders.AsNoTracking(), g => g.PurchaseOrderId, p => p.Id, (g, p) => p.SupplierId)
            .Where(supplierId => supplierIds.Contains(supplierId))
            .GroupBy(supplierId => supplierId)
            .Select(g => new { SupplierId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return receiptsBySupplier.ToDictionary(r => r.SupplierId, r => ((decimal?)null, r.Count));
    }
}
