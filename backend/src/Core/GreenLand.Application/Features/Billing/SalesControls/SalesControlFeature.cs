using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Integration.SalesControl;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesControls;

// ---- DTOs ------------------------------------------------------------------------------------

/// <param name="IsConfigured">False while no policy row exists: then only per-item minimum prices and restrictions apply.</param>
public sealed record SalesControlPolicyDto(
    decimal? MinimumMarginPercent, decimal? MaximumDiscountPercent, decimal? ManualDiscountApprovalPercent, bool FlagLossMakingSales,
    SalesControlAction Action, bool IsConfigured);

public sealed record ItemSalesControlDto(Guid ItemId, string ItemCode, string ItemName, decimal? MinimumPrice, bool IsRestricted);

public sealed record SalesControlApprovalDto(
    Guid Id, SalesControlDocumentType DocumentType, Guid DocumentId, string DocumentNumber, Guid CustomerId, string CustomerName,
    decimal DocumentAmount, string Breaches, SalesControlApprovalStatus Status, DateTimeOffset RequestedAt, string? RequestedBy,
    DateTimeOffset? DecidedAt, string? DecisionReason, Guid? WorkflowInstanceId);

// ---- Policy --------------------------------------------------------------------------------------

public sealed record GetSalesControlPolicyQuery : IQuery<Result<SalesControlPolicyDto>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-control:read";
}

public sealed class GetSalesControlPolicyQueryHandler(IApplicationDbContext dbContext) : IRequestHandler<GetSalesControlPolicyQuery, Result<SalesControlPolicyDto>>
{
    public async Task<Result<SalesControlPolicyDto>> Handle(GetSalesControlPolicyQuery request, CancellationToken cancellationToken)
    {
        var policy = await dbContext.SalesControlPolicies.AsNoTracking().FirstOrDefaultAsync(cancellationToken);

        return Result.Success(policy is null
            ? new SalesControlPolicyDto(null, null, null, false, SalesControlAction.RequireApproval, false)
            : new SalesControlPolicyDto(
                policy.MinimumMarginPercent, policy.MaximumDiscountPercent, policy.ManualDiscountApprovalPercent, policy.FlagLossMakingSales, policy.Action, true));
    }
}

public sealed record SetSalesControlPolicyCommand(
    decimal? MinimumMarginPercent, decimal? MaximumDiscountPercent, decimal? ManualDiscountApprovalPercent, bool FlagLossMakingSales, SalesControlAction Action)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-control:manage";
}

public sealed class SetSalesControlPolicyCommandValidator : AbstractValidator<SetSalesControlPolicyCommand>
{
    public SetSalesControlPolicyCommandValidator()
    {
        RuleFor(x => x.Action).IsInEnum();
        RuleFor(x => x.MinimumMarginPercent).InclusiveBetween(-100m, 100m).When(x => x.MinimumMarginPercent is not null);
        RuleFor(x => x.MaximumDiscountPercent).InclusiveBetween(0m, 100m).When(x => x.MaximumDiscountPercent is not null);
        RuleFor(x => x.ManualDiscountApprovalPercent).InclusiveBetween(0m, 100m).When(x => x.ManualDiscountApprovalPercent is not null);
    }
}

public sealed class SetSalesControlPolicyCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork) : IRequestHandler<SetSalesControlPolicyCommand, Result>
{
    public async Task<Result> Handle(SetSalesControlPolicyCommand request, CancellationToken cancellationToken)
    {
        var policy = await dbContext.SalesControlPolicies.FirstOrDefaultAsync(cancellationToken);

        if (policy is null)
        {
            await unitOfWork.Repository<SalesControlPolicy>().AddAsync(SalesControlPolicy.Create(
                request.MinimumMarginPercent, request.MaximumDiscountPercent, request.ManualDiscountApprovalPercent, request.FlagLossMakingSales, request.Action),
                cancellationToken);
        }
        else
        {
            policy.Configure(request.MinimumMarginPercent, request.MaximumDiscountPercent, request.ManualDiscountApprovalPercent, request.FlagLossMakingSales, request.Action);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Item controls ---------------------------------------------------------------------------------

public sealed record ListItemSalesControlsQuery : IQuery<Result<IReadOnlyList<ItemSalesControlDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-control:read";
}

public sealed class ListItemSalesControlsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListItemSalesControlsQuery, Result<IReadOnlyList<ItemSalesControlDto>>>
{
    public async Task<Result<IReadOnlyList<ItemSalesControlDto>>> Handle(ListItemSalesControlsQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.ItemSalesControls.AsNoTracking()
            .Join(dbContext.Items.AsNoTracking(), c => c.ItemId, i => i.Id, (c, i) => new { c.ItemId, i.Code, i.Name, c.MinimumPrice, c.IsRestricted })
            .OrderBy(r => r.Code)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ItemSalesControlDto>>(rows.Select(r => new ItemSalesControlDto(r.ItemId, r.Code, r.Name, r.MinimumPrice, r.IsRestricted)).ToList());
    }
}

/// <summary>Sets an item's minimum price (base currency) and restriction; with neither, its controls are removed.</summary>
public sealed record SetItemSalesControlCommand(Guid ItemId, decimal? MinimumPrice, bool IsRestricted) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-control:manage";
}

public sealed class SetItemSalesControlCommandValidator : AbstractValidator<SetItemSalesControlCommand>
{
    public SetItemSalesControlCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.MinimumPrice).GreaterThanOrEqualTo(0m).When(x => x.MinimumPrice is not null);
    }
}

public sealed class SetItemSalesControlCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork) : IRequestHandler<SetItemSalesControlCommand, Result>
{
    public async Task<Result> Handle(SetItemSalesControlCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure(Error.Validation("ItemSalesControl.InvalidItem", "The specified item does not exist."));

        var control = await dbContext.ItemSalesControls.FirstOrDefaultAsync(c => c.ItemId == request.ItemId, cancellationToken);

        if (request.MinimumPrice is null && !request.IsRestricted)
        {
            if (control is not null)
                dbContext.ItemSalesControls.Remove(control);
        }
        else if (control is null)
        {
            dbContext.ItemSalesControls.Add(ItemSalesControl.Create(request.ItemId, request.MinimumPrice, request.IsRestricted));
        }
        else
        {
            control.Configure(request.MinimumPrice, request.IsRestricted);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Check -------------------------------------------------------------------------------------------

/// <summary>What the controls say about an order or invoice right now, before trying to submit, confirm or post it.</summary>
public sealed record CheckSalesControlsQuery(SalesControlDocumentType DocumentType, Guid DocumentId) : IQuery<Result<SalesControlCheckDto>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-control:read";
}

public sealed class CheckSalesControlsQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<CheckSalesControlsQuery, Result<SalesControlCheckDto>>
{
    public async Task<Result<SalesControlCheckDto>> Handle(CheckSalesControlsQuery request, CancellationToken cancellationToken)
    {
        var document = await SalesControlDocuments.FindAsync(dbContext, request.DocumentType, request.DocumentId, cancellationToken);

        return document is null
            ? Result.Failure<SalesControlCheckDto>(Error.NotFound("SalesControl.DocumentNotFound", $"{request.DocumentType} '{request.DocumentId}' was not found."))
            : Result.Success(await new SalesControlEngine(dbContext, currentUser, clock).CheckAsync(document.Document, cancellationToken));
    }
}

// ---- Approvals -------------------------------------------------------------------------------------

/// <summary>
/// Asks for a document that breaks the sales controls to be allowed through (spec §125 "Require Manager Approval"),
/// decided by the <c>billing-sales-control-approval</c> workflow. Without a published definition nobody could decide
/// it, so the request is refused rather than left waiting.
/// </summary>
public sealed record RequestSalesControlApprovalCommand(SalesControlDocumentType DocumentType, Guid DocumentId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-control:request";
}

public sealed class RequestSalesControlApprovalCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RequestSalesControlApprovalCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RequestSalesControlApprovalCommand request, CancellationToken cancellationToken)
    {
        var found = await SalesControlDocuments.FindAsync(dbContext, request.DocumentType, request.DocumentId, cancellationToken);

        if (found is null)
            return Result.Failure<Guid>(Error.NotFound("SalesControlApproval.DocumentNotFound", $"{request.DocumentType} '{request.DocumentId}' was not found."));

        if (!found.StillOpen)
            return Result.Failure<Guid>(Error.Validation("SalesControlApproval.DocumentNotOpen", $"{found.Document.Number} is past the point where sales controls are checked."));

        var check = await new SalesControlEngine(dbContext, currentUser, clock).CheckAsync(found.Document, cancellationToken);

        if (check.Verdict != SalesControlVerdict.ApprovalRequired)
        {
            return Result.Failure<Guid>(Error.Validation("SalesControlApproval.NotRequired", check.Verdict switch
            {
                SalesControlVerdict.ApprovalPending => $"{found.Document.Number} already has a sales control approval waiting on the workflow.",
                SalesControlVerdict.Covered => $"{found.Document.Number} is already approved as it stands.",
                SalesControlVerdict.Blocked => "The sales controls are set to Block, not Require Approval; only an override can let it through.",
                _ => $"{found.Document.Number} breaks no sales control that needs approval.",
            }));
        }

        if (!await SalesControlWorkflowCodes.IsPublishedAsync(dbContext, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation(
                "SalesControlApproval.NoWorkflow",
                $"No '{SalesControlWorkflowCodes.DefinitionCode}' approval workflow is published, so nobody can approve this. " +
                "Publish one, or have a user with the sales control override permission let the document through."));
        }

        var document = found.Document;
        var approval = SalesControlApproval.Request(
            document.Type, document.Id, document.Number, document.CustomerId, document.Amount,
            SalesControlEngine.Describe(check.Breaches), SalesControlEngine.Signature(check.Breaches), currentUser.UserId, clock.UtcNow);

        await unitOfWork.Repository<SalesControlApproval>().AddAsync(approval, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(approval.Id);
    }
}

public sealed record ListSalesControlApprovalsQuery(SalesControlApprovalStatus? Status = null, Guid? DocumentId = null)
    : IQuery<Result<IReadOnlyList<SalesControlApprovalDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-control:read";
}

public sealed class ListSalesControlApprovalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalesControlApprovalsQuery, Result<IReadOnlyList<SalesControlApprovalDto>>>
{
    public async Task<Result<IReadOnlyList<SalesControlApprovalDto>>> Handle(ListSalesControlApprovalsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SalesControlApprovals.AsNoTracking();

        if (request.Status is { } status)
            query = query.Where(a => a.Status == status);

        if (request.DocumentId is { } documentId)
            query = query.Where(a => a.DocumentId == documentId);

        var approvals = await query.OrderByDescending(a => a.RequestedAt).Take(500).ToListAsync(cancellationToken);
        var customerIds = approvals.Select(a => a.CustomerId).Distinct().ToList();
        var names = await dbContext.Customers.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        return Result.Success<IReadOnlyList<SalesControlApprovalDto>>(approvals.Select(a => new SalesControlApprovalDto(
            a.Id, a.DocumentType, a.DocumentId, a.DocumentNumber, a.CustomerId, names.GetValueOrDefault(a.CustomerId, string.Empty), a.DocumentAmount,
            a.Breaches, a.Status, a.RequestedAt, a.CreatedBy, a.DecidedAt, a.DecisionReason, a.WorkflowInstanceId)).ToList());
    }
}

/// <summary>Orders and invoices seen the way the controls read them, and whether their controls are still to be decided.</summary>
internal static class SalesControlDocuments
{
    public sealed record Found(SalesControlDocument Document, bool StillOpen);

    public static async Task<Found?> FindAsync(IApplicationDbContext dbContext, SalesControlDocumentType type, Guid id, CancellationToken cancellationToken)
    {
        switch (type)
        {
            case SalesControlDocumentType.SalesOrder:
            {
                var order = await dbContext.SalesOrders.AsNoTracking().Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
                return order is null ? null : new Found(
                    ForOrder(order),
                    order.Status is SalesOrderStatus.Draft or SalesOrderStatus.Submitted or SalesOrderStatus.PendingApproval);
            }
            case SalesControlDocumentType.SalesInvoice:
            {
                var invoice = await dbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
                return invoice is null ? null : new Found(ForInvoice(invoice), invoice.Status == SalesInvoiceStatus.Draft);
            }
            default:
                return null;
        }
    }

    public static SalesControlDocument ForOrder(SalesOrder order) =>
        new(SalesControlDocumentType.SalesOrder, order.Id, order.Number, order.CustomerId, order.Total, order.ExchangeRate, order.Lines.Cast<PricedSalesLine>().ToList());

    public static SalesControlDocument ForInvoice(SalesInvoice invoice) =>
        new(SalesControlDocumentType.SalesInvoice, invoice.Id, invoice.Number, invoice.CustomerId, invoice.Amount, invoice.ExchangeRate,
            invoice.Lines.Cast<PricedSalesLine>().ToList());
}
