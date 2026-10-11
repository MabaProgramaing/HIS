using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Discounts;
using GreenLand.Application.Features.Billing.Numbering;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Application.Features.Billing.Rounding;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Quotations;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record QuotationDto(
    Guid Id,
    string Number,
    int Revision,
    Guid? PreviousRevisionId,
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    DateOnly QuotationDate,
    DateOnly ValidUntil,
    string? Description,
    Guid? ContractId,
    Guid? SalespersonId,
    Guid? DiscountRuleSetId,
    InvoiceDiscountType? HeaderDiscountType,
    decimal HeaderDiscountValue,
    decimal Subtotal,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal Total,
    QuotationStatus Status,
    DateTimeOffset? SentAt,
    DateTimeOffset? ClosedAt,
    Guid? SalesOrderId,
    IReadOnlyList<SalesDocumentLineDto> Lines,
    Guid? CompanyId = null,
    string? CurrencyCode = null,
    decimal ExchangeRate = 1m);

// ---- Create --------------------------------------------------------------------------------------

/// <param name="DiscountType">A manual quotation-wide discount -- or <paramref name="DiscountRuleSetId"/> for a
/// configured one. Automatic discounts for the customer, contract and date apply either way.</param>
public sealed record CreateQuotationCommand(
    Guid CustomerId,
    DateOnly QuotationDate,
    DateOnly ValidUntil,
    string? Description,
    IReadOnlyList<SalesInvoiceLineInput> Lines,
    Guid? ContractId = null,
    Guid? SalespersonId = null,
    Guid? DiscountRuleSetId = null,
    InvoiceDiscountType? DiscountType = null,
    decimal DiscountValue = 0m,
    Guid? CompanyId = null,
    string? CurrencyCode = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:quotations:write";
}

public sealed class CreateQuotationCommandValidator : AbstractValidator<CreateQuotationCommand>
{
    public CreateQuotationCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.ValidUntil).GreaterThanOrEqualTo(x => x.QuotationDate).WithMessage("A quotation cannot expire before it is issued.");
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.ContractId).NotEqual(Guid.Empty).When(x => x.ContractId is not null);
        RuleFor(x => x.SalespersonId).NotEqual(Guid.Empty).When(x => x.SalespersonId is not null);
        RuleFor(x => x.DiscountRuleSetId).NotEqual(Guid.Empty).When(x => x.DiscountRuleSetId is not null);
        RuleFor(x => x.DiscountType).IsInEnum().When(x => x.DiscountType is not null);
        RuleFor(x => x.DiscountValue).GreaterThanOrEqualTo(0m);
        RuleFor(x => x).Must(x => x.DiscountType is null || x.DiscountRuleSetId is null)
            .WithMessage("The quotation takes either a manual discount or a discount rule, not both.");
        RuleFor(x => x.Lines).NotEmpty().WithMessage("A quotation needs at least one line.");
        RuleFor(x => x.Lines.Count).LessThanOrEqualTo(500).When(x => x.Lines is not null);
        RuleForEach(x => x.Lines).SetValidator(new SalesLineInputValidator());
    }
}

public sealed class CreateQuotationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateQuotationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateQuotationCommand request, CancellationToken cancellationToken)
    {
        var withCurrency = await SalesOrders.SalesDocuments.WithCurrencyAsync(
            dbContext,
            new SalesDocumentHeader(
                request.CustomerId, request.QuotationDate, request.ContractId, request.SalespersonId,
                request.DiscountRuleSetId, request.DiscountType, request.DiscountValue),
            request.CurrencyCode, useCustomerDefault: true, cancellationToken);

        if (withCurrency.IsFailure)
            return Result.Failure<Guid>(withCurrency.FirstError);

        var header = withCurrency.Value;

        var pricing = await SalesDocuments.ValidateAndPriceAsync(
            dbContext, "Quotation", header, request.Lines.Select(SalesDocuments.SpecFrom).ToList(), cancellationToken);

        if (pricing.IsFailure)
            return Result.Failure<Guid>(pricing.FirstError);

        var company = await SalesOrders.SalesDocumentCompany.ResolveAsync(dbContext, request.CompanyId, null, "Quotation", cancellationToken);

        if (company.IsFailure)
            return Result.Failure<Guid>(company.FirstError);

        var numbering = await DocumentNumberGenerator.GenerateNextForDateAsync(
            dbContext, NumberingDocumentType.Quotation, request.QuotationDate, cancellationToken);

        if (numbering.IsFailure)
            return Result.Failure<Guid>(numbering.FirstError);

        Quotation quotation;

        try
        {
            quotation = Quotation.Create(
                _ => numbering.Value.Number, request.CustomerId, request.QuotationDate, request.ValidUntil,
                request.Description, request.ContractId, request.SalespersonId);
            quotation.SetLines(pricing.Value.Lines, pricing.Value.Discounts);
            quotation.AssignCompany(company.Value);
            quotation.SetCurrency(header.CurrencyCode, header.ExchangeRate);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Quotation.Invalid", ex.Message));
        }

        if (numbering.Value.IsNewSequence)
            dbContext.BillingNumberingSequences.Add(numbering.Value.Sequence);

        await unitOfWork.Repository<Quotation>().AddAsync(quotation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(quotation.Id);
    }
}

// ---- Revise ----------------------------------------------------------------------------------------

/// <summary>
/// Issues the next version of a quotation (spec §16 "Quote Versions"). With no <paramref name="Lines"/> the
/// new revision re-offers the previous one's lines and document discount unchanged, re-priced at the new
/// date -- the usual case of extending an expired offer; with lines, they replace the old ones outright.
/// </summary>
public sealed record ReviseQuotationCommand(
    Guid Id,
    DateOnly QuotationDate,
    DateOnly ValidUntil,
    IReadOnlyList<SalesInvoiceLineInput>? Lines = null,
    Guid? DiscountRuleSetId = null,
    InvoiceDiscountType? DiscountType = null,
    decimal DiscountValue = 0m) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:quotations:write";
}

public sealed class ReviseQuotationCommandValidator : AbstractValidator<ReviseQuotationCommand>
{
    public ReviseQuotationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ValidUntil).GreaterThanOrEqualTo(x => x.QuotationDate).WithMessage("A quotation cannot expire before it is issued.");
        RuleFor(x => x.DiscountType).IsInEnum().When(x => x.DiscountType is not null);
        RuleFor(x => x.DiscountValue).GreaterThanOrEqualTo(0m);
        RuleFor(x => x).Must(x => x.DiscountType is null || x.DiscountRuleSetId is null)
            .WithMessage("The quotation takes either a manual discount or a discount rule, not both.");
        RuleFor(x => x).Must(x => x.Lines is not null || (x.DiscountType is null && x.DiscountRuleSetId is null))
            .WithMessage("A revision that keeps the previous lines keeps its discount too; send the lines to change either.");
        RuleFor(x => x.Lines!).NotEmpty().When(x => x.Lines is not null);
        RuleForEach(x => x.Lines).SetValidator(new SalesLineInputValidator()).When(x => x.Lines is not null);
    }
}

public sealed class ReviseQuotationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ReviseQuotationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReviseQuotationCommand request, CancellationToken cancellationToken)
    {
        var current = await dbContext.Quotations.Include(q => q.Lines).FirstOrDefaultAsync(q => q.Id == request.Id, cancellationToken);

        if (current is null)
            return Result.Failure<Guid>(Error.NotFound("Quotation.NotFound", $"Quotation '{request.Id}' was not found."));

        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        var lines = request.Lines
            ?? current.Lines.OrderBy(l => l.LineNumber).Select(l => SalesDocuments.CarryOver(l, l.RevenueAccountId, l.Quantity, rounding.Line)).ToList();

        var header = request.Lines is null
            ? new SalesDocumentHeader(current.CustomerId, request.QuotationDate, current.ContractId, current.SalespersonId,
                current.DiscountRuleSetId, current.HeaderDiscountType, current.HeaderDiscountValue, current.CurrencyCode, current.ExchangeRate)
            : new SalesDocumentHeader(current.CustomerId, request.QuotationDate, current.ContractId, current.SalespersonId,
                request.DiscountRuleSetId, request.DiscountType, request.DiscountValue, current.CurrencyCode, current.ExchangeRate);

        var pricing = await SalesDocuments.ValidateAndPriceAsync(
            dbContext, "Quotation", header, lines.Select(SalesDocuments.SpecFrom).ToList(), cancellationToken);

        if (pricing.IsFailure)
            return Result.Failure<Guid>(pricing.FirstError);

        Quotation next;

        try
        {
            next = current.Revise(request.QuotationDate, request.ValidUntil);
            next.SetLines(pricing.Value.Lines, pricing.Value.Discounts);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Quotation.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Quotation.Invalid", ex.Message));
        }

        unitOfWork.Repository<Quotation>().Update(current);
        await unitOfWork.Repository<Quotation>().AddAsync(next, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(next.Id);
    }
}

// ---- Lifecycle -----------------------------------------------------------------------------------

public enum QuotationAction
{
    Send = 1,
    Accept = 2,
    Reject = 3,
    Expire = 4,
    Cancel = 5,
}

/// <summary>One of the customer-facing transitions of a quotation. They share a handler because each is a
/// single guarded state change on the aggregate with nothing else to orchestrate.</summary>
public sealed record ChangeQuotationStatusCommand(Guid Id, QuotationAction Action) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:quotations:write";
}

public sealed class ChangeQuotationStatusCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<ChangeQuotationStatusCommand, Result>
{
    public async Task<Result> Handle(ChangeQuotationStatusCommand request, CancellationToken cancellationToken)
    {
        var quotation = await dbContext.Quotations.Include(q => q.Lines).FirstOrDefaultAsync(q => q.Id == request.Id, cancellationToken);

        if (quotation is null)
            return Result.Failure(Error.NotFound("Quotation.NotFound", $"Quotation '{request.Id}' was not found."));

        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        try
        {
            switch (request.Action)
            {
                case QuotationAction.Send: quotation.Send(now); break;
                case QuotationAction.Accept: quotation.Accept(today, now); break;
                case QuotationAction.Reject: quotation.Reject(now); break;
                case QuotationAction.Expire: quotation.Expire(today, now); break;
                case QuotationAction.Cancel: quotation.Cancel(now); break;
                default: return Result.Failure(Error.Validation("Quotation.InvalidAction", "Unknown quotation action."));
            }
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("Quotation.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<Quotation>().Update(quotation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries -------------------------------------------------------------------------------------

/// <summary>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60),
/// regardless of what is asked for here.</summary>
public sealed record ListQuotationsQuery(Guid? CustomerId = null, QuotationStatus? Status = null)
    : IQuery<Result<IReadOnlyList<QuotationDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:quotations:read";

    public Guid? CompanyId { get; set; }
}

public sealed class ListQuotationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListQuotationsQuery, Result<IReadOnlyList<QuotationDto>>>
{
    public async Task<Result<IReadOnlyList<QuotationDto>>> Handle(ListQuotationsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Quotations.AsNoTracking().Include(q => q.Lines).AsQueryable();

        if (request.CustomerId is { } customerId)
            query = query.Where(q => q.CustomerId == customerId);

        if (request.CompanyId is { } companyId)
            query = query.Where(q => q.CompanyId == companyId);

        if (request.Status is { } status)
            query = query.Where(q => q.Status == status);

        var quotations = await query
            .OrderByDescending(q => q.QuotationDate)
            .ThenByDescending(q => q.Number)
            .ThenByDescending(q => q.Revision)
            .ToListAsync(cancellationToken);

        var customerIds = quotations.Select(q => q.CustomerId).Distinct().ToList();
        var customers = await dbContext.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Code, c.Name })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var lines = await SalesDocuments.LineDtosAsync(dbContext, quotations.SelectMany(q => q.Lines), cancellationToken);
        var linesById = lines.ToDictionary(l => l.Id);

        var dtos = quotations.Select(q => new QuotationDto(
            q.Id, q.Number, q.Revision, q.PreviousRevisionId, q.CustomerId, customers[q.CustomerId].Code, customers[q.CustomerId].Name,
            q.QuotationDate, q.ValidUntil, q.Description, q.ContractId, q.SalespersonId, q.DiscountRuleSetId, q.HeaderDiscountType,
            q.HeaderDiscountValue, q.Subtotal, q.DiscountTotal, q.TaxTotal, q.Total, q.Status, q.SentAt, q.ClosedAt, q.SalesOrderId,
            q.Lines.OrderBy(l => l.LineNumber).Select(l => linesById[l.Id]).ToList(), q.CompanyId, q.CurrencyCode, q.ExchangeRate)).ToList();

        return Result.Success<IReadOnlyList<QuotationDto>>(dtos);
    }
}
