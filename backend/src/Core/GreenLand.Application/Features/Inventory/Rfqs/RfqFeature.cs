using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Rfqs;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record RfqLineDto(
    Guid Id, Guid ItemId, string ItemCode, string ItemName, decimal Quantity, Guid UomId,
    string? SpecNotes, Guid? SourceRequisitionLineId);

public sealed record RfqInvitationDto(Guid Id, Guid SupplierId, string SupplierCode, string SupplierName, string Response);

public sealed record RfqDto(
    Guid Id, string Number, Guid? SourceRequisitionId, string Status, int Version, DateOnly? ResponseDueDate,
    string? Notes, DateTimeOffset CreatedAt, DateTimeOffset? SentAt,
    IReadOnlyList<RfqLineDto> Lines, IReadOnlyList<RfqInvitationDto> Invitations);

public sealed record RfqSummaryDto(
    Guid Id, string Number, string Status, int Version, DateOnly? ResponseDueDate,
    int LineCount, int InvitedCount, int RespondedCount, DateTimeOffset CreatedAt);

public sealed record RfqLineInput(Guid ItemId, decimal Quantity, Guid UomId, string? SpecNotes, Guid? SourceRequisitionLineId);

// ---- Create ----------------------------------------------------------------------------------

public sealed record CreateRfqCommand(
    Guid? SourceRequisitionId, DateOnly? ResponseDueDate, string? Notes,
    IReadOnlyList<RfqLineInput> Lines, IReadOnlyList<Guid> SupplierIds)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:rfqs:write";

    public string EntityName => "RequestForQuotation";

    public string? Summary => "RFQ created";
}

public sealed class CreateRfqCommandValidator : AbstractValidator<CreateRfqCommand>
{
    public CreateRfqCommandValidator()
    {
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(x => x.ItemId).NotEmpty();
            l.RuleFor(x => x.UomId).NotEmpty();
            l.RuleFor(x => x.Quantity).GreaterThan(0);
        });
    }
}

public sealed class CreateRfqCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CreateRfqCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRfqCommand request, CancellationToken cancellationToken)
    {
        var itemIds = request.Lines.Select(l => l.ItemId).Distinct().ToList();
        var knownItems = await dbContext.Items.AsNoTracking().CountAsync(i => itemIds.Contains(i.Id), cancellationToken);
        if (knownItems != itemIds.Count)
            return Result.Failure<Guid>(Error.Validation("Rfq.InvalidItem", "One or more specified items do not exist."));

        var uomIds = request.Lines.Select(l => l.UomId).Distinct().ToList();
        var knownUoms = await dbContext.UnitsOfMeasure.AsNoTracking().CountAsync(u => uomIds.Contains(u.Id), cancellationToken);
        if (knownUoms != uomIds.Count)
            return Result.Failure<Guid>(Error.Validation("Rfq.InvalidUom", "One or more specified units of measure do not exist."));

        if (request.SupplierIds.Count > 0)
        {
            var supplierIds = request.SupplierIds.Distinct().ToList();
            var knownSuppliers = await dbContext.Suppliers.AsNoTracking().CountAsync(s => supplierIds.Contains(s.Id), cancellationToken);
            if (knownSuppliers != supplierIds.Count)
                return Result.Failure<Guid>(Error.Validation("Rfq.InvalidSupplier", "One or more specified suppliers do not exist."));
        }

        if (request.SourceRequisitionId is { } requisitionId
            && !await dbContext.PurchaseRequisitions.AsNoTracking().AnyAsync(r => r.Id == requisitionId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Rfq.InvalidRequisition", "The specified source requisition does not exist."));

        var number = await documentNumberGenerator.GenerateAsync("RFQ", cancellationToken);
        var rfq = RequestForQuotation.Create(_ => number, request.SourceRequisitionId, request.ResponseDueDate, request.Notes);

        foreach (var line in request.Lines)
        {
            try
            {
                rfq.AddLine(line.ItemId, line.Quantity, line.UomId, line.SpecNotes, line.SourceRequisitionLineId);
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("Rfq.InvalidLine", ex.Message));
            }
        }

        foreach (var supplierId in request.SupplierIds.Distinct())
            rfq.InviteSupplier(supplierId);

        await unitOfWork.Repository<RequestForQuotation>().AddAsync(rfq, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(rfq.Id);
    }
}

// ---- Send / Amend / Close / Cancel -------------------------------------------------------

public sealed record SendRfqCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:rfqs:write";

    public string EntityName => "RequestForQuotation";

    public string? EntityId => Id.ToString();

    public string? Summary => $"RFQ {Id} sent to suppliers";
}

public sealed class SendRfqCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SendRfqCommand, Result>
{
    public async Task<Result> Handle(SendRfqCommand request, CancellationToken cancellationToken) =>
        await RfqMutation.ApplyAsync(unitOfWork, dbContext, request.Id, rfq => rfq.Send(), cancellationToken);
}

public sealed record AmendRfqCommand(Guid Id, DateOnly? ResponseDueDate, string? Notes) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:rfqs:write";

    public string EntityName => "RequestForQuotation";

    public string? EntityId => Id.ToString();

    public string? Summary => $"RFQ {Id} amended";
}

public sealed class AmendRfqCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AmendRfqCommand, Result>
{
    public async Task<Result> Handle(AmendRfqCommand request, CancellationToken cancellationToken) =>
        await RfqMutation.ApplyAsync(unitOfWork, dbContext, request.Id,
            rfq => rfq.Amend(request.ResponseDueDate, request.Notes), cancellationToken);
}

public sealed record CloseRfqCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:rfqs:write";

    public string EntityName => "RequestForQuotation";

    public string? EntityId => Id.ToString();

    public string? Summary => $"RFQ {Id} closed";
}

public sealed class CloseRfqCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CloseRfqCommand, Result>
{
    public async Task<Result> Handle(CloseRfqCommand request, CancellationToken cancellationToken) =>
        await RfqMutation.ApplyAsync(unitOfWork, dbContext, request.Id, rfq => rfq.Close(), cancellationToken);
}

public sealed record CancelRfqCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:rfqs:write";

    public string EntityName => "RequestForQuotation";

    public string? EntityId => Id.ToString();

    public string? Summary => $"RFQ {Id} cancelled";
}

public sealed class CancelRfqCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CancelRfqCommand, Result>
{
    public async Task<Result> Handle(CancelRfqCommand request, CancellationToken cancellationToken) =>
        await RfqMutation.ApplyAsync(unitOfWork, dbContext, request.Id, rfq => rfq.Cancel(), cancellationToken);
}

public sealed record RecordRfqInvitationResponseCommand(Guid Id, Guid SupplierId, RfqInvitationResponse Response)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:rfqs:write";

    public string EntityName => "RequestForQuotation";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Supplier {SupplierId} responded to RFQ {Id}";
}

public sealed class RecordRfqInvitationResponseCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordRfqInvitationResponseCommand, Result>
{
    public async Task<Result> Handle(RecordRfqInvitationResponseCommand request, CancellationToken cancellationToken) =>
        await RfqMutation.ApplyAsync(unitOfWork, dbContext, request.Id,
            rfq => rfq.RecordInvitationResponse(request.SupplierId, request.Response), cancellationToken);
}

/// <summary>Shared load → mutate → save path for the RFQ state-machine commands.</summary>
internal static class RfqMutation
{
    public static async Task<Result> ApplyAsync(
        IUnitOfWork unitOfWork, IApplicationDbContext dbContext, Guid id,
        Action<RequestForQuotation> mutate, CancellationToken cancellationToken)
    {
        var rfq = await dbContext.RequestsForQuotation
            .Include(r => r.Lines)
            .Include(r => r.Invitations)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (rfq is null)
            return Result.Failure(Error.NotFound("Rfq.NotFound", $"RFQ '{id}' was not found."));

        try
        {
            mutate(rfq);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("Rfq.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<RequestForQuotation>().Update(rfq);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Queries --------------------------------------------------------------------------

public sealed record ListRfqsQuery(string? Status = null) : IQuery<Result<IReadOnlyList<RfqSummaryDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:rfqs:read";
}

public sealed class ListRfqsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRfqsQuery, Result<IReadOnlyList<RfqSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<RfqSummaryDto>>> Handle(ListRfqsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RequestsForQuotation.AsNoTracking()
            .Include(r => r.Lines)
            .Include(r => r.Invitations)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Status) && Enum.TryParse<RfqStatus>(request.Status, true, out var status))
            query = query.Where(r => r.Status == status);

        var list = await query.OrderByDescending(r => r.Id).Take(200).ToListAsync(cancellationToken);

        var dtos = list
            .Select(r => new RfqSummaryDto(
                r.Id, r.Number, r.Status.ToString(), r.Version, r.ResponseDueDate,
                r.Lines.Count, r.Invitations.Count,
                r.Invitations.Count(i => i.Response == RfqInvitationResponse.Responded), r.CreatedAt))
            .ToList();

        return Result.Success<IReadOnlyList<RfqSummaryDto>>(dtos);
    }
}

public sealed record GetRfqByIdQuery(Guid Id) : IQuery<Result<RfqDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:rfqs:read";
}

public sealed class GetRfqByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetRfqByIdQuery, Result<RfqDto>>
{
    public async Task<Result<RfqDto>> Handle(GetRfqByIdQuery request, CancellationToken cancellationToken)
    {
        var rfq = await dbContext.RequestsForQuotation.AsNoTracking()
            .Include(r => r.Lines)
            .Include(r => r.Invitations)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (rfq is null)
            return Result.Failure<RfqDto>(Error.NotFound("Rfq.NotFound", $"RFQ '{request.Id}' was not found."));

        var itemIds = rfq.Lines.Select(l => l.ItemId).ToList();
        var items = (await dbContext.Items.AsNoTracking()
                .Where(i => itemIds.Contains(i.Id))
                .Select(i => new { i.Id, i.Code, i.Name })
                .ToListAsync(cancellationToken))
            .ToDictionary(i => i.Id);

        var supplierIds = rfq.Invitations.Select(i => i.SupplierId).ToList();
        var suppliers = (await dbContext.Suppliers.AsNoTracking()
                .Where(s => supplierIds.Contains(s.Id))
                .Select(s => new { s.Id, s.Code, s.Name })
                .ToListAsync(cancellationToken))
            .ToDictionary(s => s.Id);

        var lines = rfq.Lines
            .Select(l => new RfqLineDto(
                l.Id, l.ItemId,
                items.TryGetValue(l.ItemId, out var it) ? it.Code : string.Empty,
                items.TryGetValue(l.ItemId, out var it2) ? it2.Name : string.Empty,
                l.Quantity, l.UomId, l.SpecNotes, l.SourceRequisitionLineId))
            .ToList();

        var invitations = rfq.Invitations
            .Select(i => new RfqInvitationDto(
                i.Id, i.SupplierId,
                suppliers.TryGetValue(i.SupplierId, out var s) ? s.Code : string.Empty,
                suppliers.TryGetValue(i.SupplierId, out var s2) ? s2.Name : string.Empty,
                i.Response.ToString()))
            .ToList();

        return Result.Success(new RfqDto(
            rfq.Id, rfq.Number, rfq.SourceRequisitionId, rfq.Status.ToString(), rfq.Version,
            rfq.ResponseDueDate, rfq.Notes, rfq.CreatedAt, rfq.SentAt, lines, invitations));
    }
}
