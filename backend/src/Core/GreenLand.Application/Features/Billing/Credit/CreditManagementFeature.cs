using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Integration.CreditLimit;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Credit;

// ---- DTOs ------------------------------------------------------------------------------------

/// <param name="IsConfigured">False while no policy row exists and the built-in default applies.</param>
public sealed record CreditControlPolicyDto(CreditLimitAction LimitAction, bool IsConfigured);

public sealed record CreditLimitApprovalDto(
    Guid Id,
    CreditDocumentType DocumentType,
    Guid DocumentId,
    string DocumentNumber,
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    decimal DocumentAmount,
    decimal ExposureAtRequest,
    decimal CreditLimitAtRequest,
    decimal ExcessAmount,
    CreditLimitApprovalStatus Status,
    DateTimeOffset RequestedAt,
    string? RequestedBy,
    DateTimeOffset? DecidedAt,
    string? DecisionReason,
    Guid? WorkflowInstanceId);

// ---- Policy --------------------------------------------------------------------------------------

public sealed record GetCreditControlPolicyQuery : IQuery<Result<CreditControlPolicyDto>>, IRequirePermission
{
    public string PermissionCode => "billing:credit:read";
}

public sealed class GetCreditControlPolicyQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCreditControlPolicyQuery, Result<CreditControlPolicyDto>>
{
    public async Task<Result<CreditControlPolicyDto>> Handle(GetCreditControlPolicyQuery request, CancellationToken cancellationToken)
    {
        var action = await dbContext.CreditControlPolicies.AsNoTracking()
            .Select(p => (CreditLimitAction?)p.LimitAction)
            .FirstOrDefaultAsync(cancellationToken);

        return Result.Success(new CreditControlPolicyDto(action ?? CreditControlPolicy.DefaultAction, action is not null));
    }
}

/// <summary>Sets what a credit-limit breach does for every customer that has no action of its own.</summary>
public sealed record SetCreditControlPolicyCommand(CreditLimitAction LimitAction) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:credit:manage";
}

public sealed class SetCreditControlPolicyCommandValidator : AbstractValidator<SetCreditControlPolicyCommand>
{
    public SetCreditControlPolicyCommandValidator() => RuleFor(x => x.LimitAction).IsInEnum();
}

public sealed class SetCreditControlPolicyCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetCreditControlPolicyCommand, Result>
{
    public async Task<Result> Handle(SetCreditControlPolicyCommand request, CancellationToken cancellationToken)
    {
        var policy = await dbContext.CreditControlPolicies.FirstOrDefaultAsync(cancellationToken);

        if (policy is null)
        {
            await unitOfWork.Repository<CreditControlPolicy>().AddAsync(CreditControlPolicy.Create(request.LimitAction), cancellationToken);
        }
        else
        {
            policy.Configure(request.LimitAction);
            unitOfWork.Repository<CreditControlPolicy>().Update(policy);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Customer credit terms ----------------------------------------------------------------------

/// <param name="CreditLimit">Zero means no limit is enforced.</param>
/// <param name="CreditLimitAction">Null follows the system-wide policy.</param>
public sealed record SetCustomerCreditTermsCommand(Guid CustomerId, decimal CreditLimit, CreditLimitAction? CreditLimitAction)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:credit:manage";
}

public sealed class SetCustomerCreditTermsCommandValidator : AbstractValidator<SetCustomerCreditTermsCommand>
{
    public SetCustomerCreditTermsCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.CreditLimitAction).IsInEnum().When(x => x.CreditLimitAction is not null);
    }
}

public sealed class SetCustomerCreditTermsCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetCustomerCreditTermsCommand, Result>
{
    public async Task<Result> Handle(SetCustomerCreditTermsCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Customer>();
        var customer = await repository.GetByIdAsync(request.CustomerId, cancellationToken);

        if (customer is null)
            return Result.Failure(Error.NotFound("Customer.NotFound", $"Customer '{request.CustomerId}' was not found."));

        customer.SetCreditTerms(request.CreditLimit, request.CreditLimitAction);

        repository.Update(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Exposure -------------------------------------------------------------------------------------

/// <summary>Every customer's credit position (spec §13), for the customer page.</summary>
public sealed record ListCreditExposuresQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<CreditExposureDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:credit:read";
}

public sealed class ListCreditExposuresQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<ListCreditExposuresQuery, Result<IReadOnlyList<CreditExposureDto>>>
{
    public async Task<Result<IReadOnlyList<CreditExposureDto>>> Handle(ListCreditExposuresQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyCollection<Guid>? ids = request.IncludeInactive
            ? null
            : await dbContext.Customers.AsNoTracking().Where(c => c.IsActive).Select(c => c.Id).ToListAsync(cancellationToken);

        var exposures = await new CreditControl(dbContext, currentUser, clock).ExposuresAsync(ids, cancellationToken);

        return Result.Success<IReadOnlyList<CreditExposureDto>>(exposures.OrderBy(e => e.CustomerCode).ToList());
    }
}

public sealed record GetCustomerCreditExposureQuery(Guid CustomerId) : IQuery<Result<CreditExposureDto>>, IRequirePermission
{
    public string PermissionCode => "billing:credit:read";
}

public sealed class GetCustomerCreditExposureQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<GetCustomerCreditExposureQuery, Result<CreditExposureDto>>
{
    public async Task<Result<CreditExposureDto>> Handle(GetCustomerCreditExposureQuery request, CancellationToken cancellationToken)
    {
        var exposure = await new CreditControl(dbContext, currentUser, clock).ExposureAsync(request.CustomerId, cancellationToken);

        return exposure is null
            ? Result.Failure<CreditExposureDto>(Error.NotFound("Customer.NotFound", $"Customer '{request.CustomerId}' was not found."))
            : Result.Success(exposure);
    }
}

/// <summary>What confirming an order or posting an invoice would do to the customer's credit, before trying it --
/// so a Warn breach can be shown and a Block/RequireApproval one explained up front.</summary>
public sealed record CheckCreditQuery(Guid CustomerId, CreditDocumentType DocumentType, Guid? DocumentId, decimal Amount)
    : IQuery<Result<CreditCheckDto>>, IRequirePermission
{
    public string PermissionCode => "billing:credit:read";
}

public sealed class CheckCreditQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<CheckCreditQuery, Result<CreditCheckDto>>
{
    public async Task<Result<CreditCheckDto>> Handle(CheckCreditQuery request, CancellationToken cancellationToken)
    {
        var check = await new CreditControl(dbContext, currentUser, clock)
            .CheckAsync(request.CustomerId, request.DocumentType, request.DocumentId, request.Amount, cancellationToken);

        return check is null
            ? Result.Failure<CreditCheckDto>(Error.NotFound("Customer.NotFound", $"Customer '{request.CustomerId}' was not found."))
            : Result.Success(check);
    }
}

// ---- Approvals ------------------------------------------------------------------------------------

/// <summary>
/// Asks for a document to be allowed past its customer's credit limit (spec §13 "Require Approval"). The request is
/// decided by the <c>billing-credit-limit-approval</c> workflow on the shared platform; without a published
/// definition there is nobody to decide it, so the request is refused rather than left waiting forever.
/// </summary>
public sealed record RequestCreditApprovalCommand(CreditDocumentType DocumentType, Guid DocumentId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:credit:request";
}

public sealed class RequestCreditApprovalCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RequestCreditApprovalCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RequestCreditApprovalCommand request, CancellationToken cancellationToken)
    {
        var document = await CreditDocuments.FindAsync(dbContext, request.DocumentType, request.DocumentId, cancellationToken);

        if (document is null)
            return Result.Failure<Guid>(Error.NotFound("CreditLimitApproval.DocumentNotFound", $"{request.DocumentType} '{request.DocumentId}' was not found."));

        if (!document.AwaitingCreditDecision)
            return Result.Failure<Guid>(Error.Validation(
                "CreditLimitApproval.DocumentNotOpen", $"{document.Number} is past the point where its credit is checked."));

        var check = await new CreditControl(dbContext, currentUser, clock)
            .CheckAsync(document.CustomerId, request.DocumentType, request.DocumentId, document.Amount, cancellationToken);

        if (check is null || check.Verdict != CreditCheckVerdict.ApprovalRequired)
            return Result.Failure<Guid>(Error.Validation("CreditLimitApproval.NotRequired", check?.Verdict switch
            {
                CreditCheckVerdict.ApprovalPending => $"{document.Number} already has a credit approval waiting on the workflow.",
                CreditCheckVerdict.Covered => $"{document.Number} is already approved for this amount.",
                CreditCheckVerdict.Blocked => $"{document.Number}'s customer is on Block, not Require Approval; only an override can let it through.",
                _ => $"{document.Number} is within its customer's credit and needs no approval.",
            }));

        if (!await CreditLimitWorkflowCodes.IsPublishedAsync(dbContext, cancellationToken))
            return Result.Failure<Guid>(Error.Validation(
                "CreditLimitApproval.NoWorkflow",
                $"No '{CreditLimitWorkflowCodes.DefinitionCode}' approval workflow is published, so nobody can approve this. " +
                "Publish one, or have a user with the credit override permission let the document through."));

        var approval = CreditLimitApproval.Request(
            request.DocumentType, request.DocumentId, document.Number, document.CustomerId, document.Amount,
            check.Exposure.Exposure, check.Exposure.CreditLimit, currentUser.UserId, clock.UtcNow);

        await unitOfWork.Repository<CreditLimitApproval>().AddAsync(approval, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(approval.Id);
    }
}

public sealed record ListCreditLimitApprovalsQuery(Guid? CustomerId = null, CreditLimitApprovalStatus? Status = null, Guid? DocumentId = null)
    : IQuery<Result<IReadOnlyList<CreditLimitApprovalDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:credit:read";
}

public sealed class ListCreditLimitApprovalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCreditLimitApprovalsQuery, Result<IReadOnlyList<CreditLimitApprovalDto>>>
{
    public async Task<Result<IReadOnlyList<CreditLimitApprovalDto>>> Handle(ListCreditLimitApprovalsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CreditLimitApprovals.AsNoTracking();

        if (request.CustomerId is { } customerId)
            query = query.Where(a => a.CustomerId == customerId);

        if (request.Status is { } status)
            query = query.Where(a => a.Status == status);

        if (request.DocumentId is { } documentId)
            query = query.Where(a => a.DocumentId == documentId);

        var approvals = await query.OrderByDescending(a => a.RequestedAt).Take(500).ToListAsync(cancellationToken);

        var customerIds = approvals.Select(a => a.CustomerId).Distinct().ToList();
        var customers = await dbContext.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Code, c.Name })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        return Result.Success<IReadOnlyList<CreditLimitApprovalDto>>(approvals.Select(a => new CreditLimitApprovalDto(
            a.Id, a.DocumentType, a.DocumentId, a.DocumentNumber, a.CustomerId,
            customers.GetValueOrDefault(a.CustomerId)?.Code ?? string.Empty, customers.GetValueOrDefault(a.CustomerId)?.Name ?? string.Empty,
            a.DocumentAmount, a.ExposureAtRequest, a.CreditLimitAtRequest, a.ExcessAmount, a.Status, a.RequestedAt, a.CreatedBy,
            a.DecidedAt, a.DecisionReason, a.WorkflowInstanceId)).ToList());
    }
}

/// <summary>The two credit-checked documents seen the same way: who, how much, and whether their credit is still to be decided.</summary>
internal static class CreditDocuments
{
    public sealed record Document(Guid CustomerId, string Number, decimal Amount, bool AwaitingCreditDecision);

    public static async Task<Document?> FindAsync(IApplicationDbContext dbContext, CreditDocumentType type, Guid id, CancellationToken cancellationToken) =>
        type switch
        {
            CreditDocumentType.SalesOrder => await dbContext.SalesOrders.AsNoTracking()
                .Where(o => o.Id == id)
                .Select(o => new Document(o.CustomerId, o.Number, o.Total,
                    o.Status == SalesOrderStatus.Draft || o.Status == SalesOrderStatus.Submitted || o.Status == SalesOrderStatus.PendingApproval))
                .FirstOrDefaultAsync(cancellationToken),
            CreditDocumentType.SalesInvoice => await dbContext.SalesInvoices.AsNoTracking()
                .Where(i => i.Id == id)
                .Select(i => new Document(i.CustomerId, i.Number, i.Amount, i.Status == SalesInvoiceStatus.Draft))
                .FirstOrDefaultAsync(cancellationToken),
            _ => null,
        };
}
