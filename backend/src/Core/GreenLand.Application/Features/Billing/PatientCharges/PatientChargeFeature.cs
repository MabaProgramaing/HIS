using System.Globalization;
using FluentValidation;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PriceLists.Queries.GetItemPrice;
using GreenLand.Application.Features.Billing.Rounding;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;
using GreenLand.Application.Features.Pharmacy.Integration;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Billing.PatientCharges;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PatientChargeDto(
    Guid Id,
    string SourceType,
    Guid SourceId,
    Guid PatientId,
    Guid EncounterId,
    Guid ItemId,
    string? ItemCode,
    string? ItemName,
    decimal OriginalQuantity,
    decimal Quantity,
    decimal CreditDueQuantity,
    decimal CreditedQuantity,
    DateTimeOffset ChargedAt,
    PatientChargeStatus Status,
    Guid? SalesInvoiceId,
    string? SalesInvoiceNumber,
    Guid? CreditNoteId);

// ---- Capture: the Pharmacy -> Billing bridge ---------------------------------------------------

/// <summary>
/// The Billing end of the pharmacy charge bridge (spec §41). Pharmacy stages <c>Pharmacy.DispenseLine.Charged.v1</c>
/// once per dispensed line, in the same transaction as the dispense, and says plainly that it prices nothing --
/// "Billing decides". This is that decision's first half: it records what was handed over to whom as a
/// <see cref="PatientCharge"/> and leaves pricing to invoicing, so a charge is never lost because no price list
/// was ready, and never priced twice.
///
/// <para>The outbox is at-least-once, so a redelivery must not charge twice: the inbox guard is checked first, and
/// the charge's own (source, source id) uniqueness is the second line. A charge reversal for a line that was
/// never captured is logged and dropped rather than invented -- there is nothing to take off.</para>
/// </summary>
public sealed class PharmacyChargeCaptureHandler(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    IInboxGuard inboxGuard,
    IDateTimeProvider clock,
    ILogger<PharmacyChargeCaptureHandler> logger)
    : INotificationHandler<IntegrationEventNotification>
{
    /// <summary>The inbox source this handler records its processed events under.</summary>
    public const string InboxSource = "pharmacy-charges";

    public async Task Handle(IntegrationEventNotification notification, CancellationToken cancellationToken)
    {
        var message = notification.Event;

        if (message.EventType is not (PharmacyEventTypes.DispenseLineCharged or PharmacyEventTypes.DispenseLineChargeReversed))
            return;

        var messageId = message.EventId.ToString();

        if (await inboxGuard.AlreadyProcessedAsync(messageId, InboxSource, cancellationToken))
            return;

        PatientCharge? returnedAfterInvoicing = null;

        if (message.EventType == PharmacyEventTypes.DispenseLineCharged)
            await CaptureAsync(message, cancellationToken);
        else
            returnedAfterInvoicing = await ReverseAsync(message, cancellationToken);

        // Recorded before anything saves, so the charge change, the inbox row and a credit note that follows from it all
        // commit together: a redelivery after a crash finds the inbox row and does nothing twice.
        await inboxGuard.MarkProcessedAsync(messageId, InboxSource, message.EventType, cancellationToken: cancellationToken);

        if (returnedAfterInvoicing is { CreditDueQuantity: > 0, SalesInvoiceId: { } invoiceId })
        {
            var entryDate = DateOnly.FromDateTime(message.OccurredAt.UtcDateTime);
            var period = await dbContext.FiscalPeriods.AsNoTracking()
                .FirstOrDefaultAsync(p => p.StartDate <= entryDate && p.EndDate >= entryDate && p.Status == FiscalPeriodStatus.Open, cancellationToken);

            if (period is not null)
            {
                var credited = await PatientChargeCredits.CreditAsync(
                    dbContext, unitOfWork, clock, invoiceId, [returnedAfterInvoicing], period.Id, entryDate, cancellationToken);

                if (credited.IsFailure)
                    logger.LogInformation(
                        "Return on patient charge {ChargeId} was left as credit due: {Reason}", returnedAfterInvoicing.Id, credited.FirstError.Message);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task CaptureAsync(IntegrationEvent message, CancellationToken cancellationToken)
    {
        if (!TryGuid(message, "patientId", out var patientId)
            || !TryGuid(message, "encounterId", out var encounterId)
            || !TryGuid(message, "inventoryItemId", out var itemId)
            || !TryQuantity(message, out var quantity)
            || quantity <= 0)
        {
            logger.LogWarning("Pharmacy charge event {EventId} could not be read; no patient charge was captured.", message.EventId);
            return;
        }

        var sourceId = message.AggregateId;

        var exists = await dbContext.PatientCharges.AsNoTracking()
            .AnyAsync(c => c.SourceType == PatientCharge.PharmacyDispenseLineSource && c.SourceId == sourceId, cancellationToken);

        if (exists)
            return;

        dbContext.PatientCharges.Add(PatientCharge.Create(
            PatientCharge.PharmacyDispenseLineSource, sourceId, patientId, encounterId, itemId, quantity, message.OccurredAt));
    }

    /// <summary>Returns the charge when the reversal landed on an invoiced one, so a credit can follow.</summary>
    private async Task<PatientCharge?> ReverseAsync(IntegrationEvent message, CancellationToken cancellationToken)
    {
        // The reversal names the same dispense line the charge was raised for -- correlation is by identity.
        var sourceId = TryGuid(message, "dispenseLineId", out var lineId) ? lineId : message.AggregateId;

        if (!TryQuantity(message, out var quantity) || quantity <= 0)
        {
            logger.LogWarning("Pharmacy charge reversal {EventId} could not be read; nothing was taken off.", message.EventId);
            return null;
        }

        var charge = await dbContext.PatientCharges
            .FirstOrDefaultAsync(c => c.SourceType == PatientCharge.PharmacyDispenseLineSource && c.SourceId == sourceId, cancellationToken);

        if (charge is null)
        {
            logger.LogWarning(
                "Pharmacy charge reversal {EventId} names dispense line {SourceId}, which has no captured charge.",
                message.EventId, sourceId);

            return null;
        }

        charge.ApplyReversal(quantity, message.OccurredAt);

        return charge.Status == PatientChargeStatus.Invoiced ? charge : null;
    }

    private static bool TryGuid(IntegrationEvent message, string key, out Guid value)
    {
        value = Guid.Empty;
        return message.Payload.TryGetValue(key, out var text) && Guid.TryParse(text, out value) && value != Guid.Empty;
    }

    private static bool TryQuantity(IntegrationEvent message, out decimal value)
    {
        value = 0m;
        return message.Payload.TryGetValue("quantity", out var text)
            && decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
    }
}

// ---- Invoicing ---------------------------------------------------------------------------------

/// <summary>The customer account that is a patient's own: the one linked to them, or one created from the patient record.</summary>
internal static class PatientAccounts
{
    public static async Task<Result<Guid>> EnsureAsync(
        IUnitOfWork unitOfWork, IApplicationDbContext dbContext, Guid patientId, CancellationToken cancellationToken)
    {
        var existing = await dbContext.Customers.AsNoTracking()
            .Where(c => c.PatientId == patientId)
            .Select(c => new { c.Id, c.Code, c.IsActive })
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            return existing.IsActive
                ? Result.Success(existing.Id)
                : Result.Failure<Guid>(Error.Validation(
                    "PatientCharges.PatientAccountInactive", $"The patient's account {existing.Code} is deactivated."));
        }

        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == patientId)
            .Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName, p.Email })
            .FirstOrDefaultAsync(cancellationToken);

        if (patient is null)
            return Result.Failure<Guid>(Error.NotFound("PatientCharges.PatientNotFound", $"Patient '{patientId}' was not found."));

        var code = $"PAT-{patient.Mrn}".ToUpperInvariant();
        code = code.Length > 32 ? code[..32] : code;

        if (await dbContext.Customers.AsNoTracking().AnyAsync(c => c.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict(
                "PatientCharges.AccountCodeTaken",
                $"Customer code {code} is already used by another customer. Link that customer to the patient, or name a customer to invoice."));

        // No credit limit and immediate payment terms: the account exists to bill a visit, not to extend credit.
        var customer = Customer.Create(code, $"{patient.FirstName} {patient.LastName}", patient.Email, 0m, 0);
        customer.LinkToPatient(patientId);

        await unitOfWork.Repository<Customer>().AddAsync(customer, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(customer.Id);
    }
}

/// <summary>Lets the invoice that billed some charges give them back when it is cancelled or voided.</summary>
internal static class PatientChargeInvoicing
{
    public static async Task ReleaseAsync(IApplicationDbContext dbContext, Guid salesInvoiceId, CancellationToken cancellationToken)
    {
        var charges = await dbContext.PatientCharges
            .Where(c => c.SalesInvoiceId == salesInvoiceId && c.Status == PatientChargeStatus.Invoiced)
            .ToListAsync(cancellationToken);

        foreach (var charge in charges)
            charge.ReleaseFromInvoice(TimeProvider.System.GetUtcNow());
    }
}

/// <summary>
/// Bills a patient's open charges on one draft sales invoice. With no <paramref name="CustomerId"/> they go to the
/// patient's own account -- the customer linked to that patient, created from the patient record on first use; name a
/// customer to bill an insurer or an employer instead. Each item is priced from <paramref name="PriceListId"/> (else the
/// default price list in <see cref="PatientChargePolicy"/>) as of the invoice date at the combined quantity, and an item
/// the list does not price stops the whole invoice rather than being billed at zero.
/// </summary>
/// <param name="EncounterId">Invoice one visit's charges.</param>
/// <param name="PatientId">Invoice everything the patient has open, across visits. Give at least one of the two.</param>
/// <param name="TaxCodeId">Applied to every line; null uses the default tax code in <see cref="PatientChargePolicy"/>, and with none set bills them untaxed.</param>
public sealed record InvoicePatientChargesCommand(
    Guid FiscalPeriodId,
    DateOnly InvoiceDate,
    Guid? CustomerId = null,
    Guid? PriceListId = null,
    Guid? EncounterId = null,
    Guid? PatientId = null,
    Guid? TaxCodeId = null,
    Guid? CompanyId = null,
    Guid? BranchId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    /// <remarks>Holding this is what allows drafting a sales invoice for patient charges; it does not need
    /// the general sales-invoice write grant, so cashiers can bill visits without keying free invoices.</remarks>
    public string PermissionCode => "billing:patient-charges:invoice";
}

public sealed class InvoicePatientChargesCommandValidator : AbstractValidator<InvoicePatientChargesCommand>
{
    public InvoicePatientChargesCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEqual(Guid.Empty).When(x => x.CustomerId is not null);
        RuleFor(x => x.PriceListId).NotEqual(Guid.Empty).When(x => x.PriceListId is not null);
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x).Must(x => x.EncounterId is not null || x.PatientId is not null)
            .WithMessage("Give the encounter or the patient whose charges are to be invoiced.");
    }
}

public sealed class InvoicePatientChargesCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<InvoicePatientChargesCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(InvoicePatientChargesCommand request, CancellationToken cancellationToken)
    {
        var query = dbContext.PatientCharges.Where(c => c.Status == PatientChargeStatus.Open && c.Quantity > 0);

        if (request.EncounterId is { } encounterId)
            query = query.Where(c => c.EncounterId == encounterId);

        if (request.PatientId is { } patientId)
            query = query.Where(c => c.PatientId == patientId);

        var charges = (await query.ToListAsync(cancellationToken)).OrderBy(c => c.ChargedAt).ToList();

        if (charges.Count == 0)
            return Result.Failure<Guid>(Error.Validation("PatientCharges.NothingToInvoice", "There are no open charges to invoice."));

        var policy = await dbContext.PatientChargePolicies.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var priceListId = request.PriceListId ?? policy?.DefaultPriceListId;
        var taxCodeId = request.TaxCodeId ?? policy?.DefaultTaxCodeId;

        if (priceListId is null)
            return Result.Failure<Guid>(Error.Validation(
                "PatientCharges.NoPriceList", "No price list was given and no default price list is configured for patient charges."));

        if (!await dbContext.PriceLists.AsNoTracking().AnyAsync(p => p.Id == priceListId && p.IsActive, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("PatientCharges.InvalidPriceList", "The price list does not exist or is deactivated."));

        var priceHandler = new GetItemPriceQueryHandler(dbContext);
        var lines = new List<SalesInvoiceLineInput>();
        var unpriced = new List<Guid>();

        foreach (var group in charges.GroupBy(c => c.ItemId))
        {
            var quantity = group.Sum(c => c.Quantity);
            var price = await priceHandler.Handle(new GetItemPriceQuery(priceListId.Value, group.Key, quantity, request.InvoiceDate), cancellationToken);

            if (price.IsFailure)
            {
                unpriced.Add(group.Key);
                continue;
            }

            lines.Add(new SalesInvoiceLineInput(group.Key, null, quantity, price.Value.Price, null, 0m, null, taxCodeId, null));
        }

        if (unpriced.Count > 0)
        {
            var codes = await dbContext.Items.AsNoTracking()
                .Where(i => unpriced.Contains(i.Id)).Select(i => i.Code).ToListAsync(cancellationToken);

            return Result.Failure<Guid>(Error.Validation(
                "PatientCharges.ItemNotPriced",
                $"The price list has no price on {request.InvoiceDate:yyyy-MM-dd} for: {string.Join(", ", codes)}. Nothing was invoiced."));
        }

        // Priced first, so an invoice that cannot be priced never creates a patient account as a side effect.
        var customerId = request.CustomerId;

        if (customerId is null)
        {
            var patients = charges.Select(c => c.PatientId).Distinct().ToList();

            if (patients.Count > 1)
                return Result.Failure<Guid>(Error.Validation(
                    "PatientCharges.MixedPatients",
                    "These charges belong to more than one patient. Name the customer to invoice, or invoice one patient at a time."));

            var account = await PatientAccounts.EnsureAsync(unitOfWork, dbContext, patients[0], cancellationToken);

            if (account.IsFailure)
                return Result.Failure<Guid>(account.FirstError);

            customerId = account.Value;
        }

        var command = new CreateSalesInvoiceCommand(
            customerId.Value, request.FiscalPeriodId, request.InvoiceDate,
            ReceivableAccountId: null, RevenueAccountId: null, TaxAccountId: null,
            "Patient charges", lines, CompanyId: request.CompanyId, BranchId: request.BranchId);

        var drafted = await SalesInvoiceDrafting.DraftAsync(dbContext, command, source: null, cancellationToken);

        if (drafted.IsFailure)
            return Result.Failure<Guid>(drafted.FirstError);

        var invoice = drafted.Value.Invoice;

        // One save for the invoice and for every charge it bills, so a charge is never billed without the invoice
        // existing, and an invoice never exists with its charges still open to be billed again.
        await SalesInvoiceDrafting.AddAsync(unitOfWork, dbContext, drafted.Value, cancellationToken);

        foreach (var charge in charges)
            charge.MarkInvoiced(invoice.Id, clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(invoice.Id);
    }
}

// ---- Queries -----------------------------------------------------------------------------------

public sealed record ListPatientChargesQuery(Guid? PatientId = null, Guid? EncounterId = null, PatientChargeStatus? Status = null)
    : IQuery<Result<IReadOnlyList<PatientChargeDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:patient-charges:read";
}

public sealed class ListPatientChargesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPatientChargesQuery, Result<IReadOnlyList<PatientChargeDto>>>
{
    public async Task<Result<IReadOnlyList<PatientChargeDto>>> Handle(ListPatientChargesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PatientCharges.AsNoTracking().AsQueryable();

        if (request.PatientId is { } patientId)
            query = query.Where(c => c.PatientId == patientId);

        if (request.EncounterId is { } encounterId)
            query = query.Where(c => c.EncounterId == encounterId);

        if (request.Status is { } status)
            query = query.Where(c => c.Status == status);

        var charges = await query.OrderByDescending(c => c.ChargedAt).Take(1000).ToListAsync(cancellationToken);

        var itemIds = charges.Select(c => c.ItemId).Distinct().ToList();
        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var invoiceIds = charges.Select(c => c.SalesInvoiceId).OfType<Guid>().Distinct().ToList();
        var invoiceNumbers = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => invoiceIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Number, cancellationToken);

        var dtos = charges.Select(c => new PatientChargeDto(
                c.Id, c.SourceType, c.SourceId, c.PatientId, c.EncounterId, c.ItemId,
                items.GetValueOrDefault(c.ItemId)?.Code, items.GetValueOrDefault(c.ItemId)?.Name,
                c.OriginalQuantity, c.Quantity, c.CreditDueQuantity, c.CreditedQuantity, c.ChargedAt, c.Status,
                c.SalesInvoiceId, c.SalesInvoiceId is { } id ? invoiceNumbers.GetValueOrDefault(id) : null, c.CreditNoteId))
            .ToList();

        return Result.Success<IReadOnlyList<PatientChargeDto>>(dtos);
    }
}

// ---- Policy ------------------------------------------------------------------------------------

public sealed record PatientChargePolicyDto(Guid? DefaultPriceListId, Guid? DefaultTaxCodeId = null);

public sealed record GetPatientChargePolicyQuery : IQuery<Result<PatientChargePolicyDto>>, IRequirePermission
{
    public string PermissionCode => "billing:patient-charges:read";
}

public sealed class GetPatientChargePolicyQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPatientChargePolicyQuery, Result<PatientChargePolicyDto>>
{
    public async Task<Result<PatientChargePolicyDto>> Handle(GetPatientChargePolicyQuery request, CancellationToken cancellationToken)
    {
        var policy = await dbContext.PatientChargePolicies.AsNoTracking()
            .Select(p => new PatientChargePolicyDto(p.DefaultPriceListId, p.DefaultTaxCodeId))
            .FirstOrDefaultAsync(cancellationToken);

        return Result.Success(policy ?? new PatientChargePolicyDto(null, null));
    }
}

/// <summary>Sets the price list and the tax code patient charges are invoiced with when invoicing names none; null clears each.</summary>
public sealed record SetPatientChargePolicyCommand(Guid? DefaultPriceListId, Guid? DefaultTaxCodeId = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:patient-charges:manage";
}

public sealed class SetPatientChargePolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetPatientChargePolicyCommand, Result>
{
    public async Task<Result> Handle(SetPatientChargePolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.DefaultPriceListId is { } priceListId
            && !await dbContext.PriceLists.AsNoTracking().AnyAsync(p => p.Id == priceListId && p.IsActive, cancellationToken))
        {
            return Result.Failure(Error.Validation("PatientCharges.InvalidPriceList", "The price list does not exist or is deactivated."));
        }

        if (request.DefaultTaxCodeId is { } taxCodeId
            && !await dbContext.TaxCodes.AsNoTracking().AnyAsync(t => t.Id == taxCodeId && t.IsActive, cancellationToken))
        {
            return Result.Failure(Error.Validation("PatientCharges.InvalidTaxCode", "The tax code does not exist or is deactivated."));
        }

        var policy = await dbContext.PatientChargePolicies.FirstOrDefaultAsync(cancellationToken);

        if (policy is null)
            await unitOfWork.Repository<PatientChargePolicy>().AddAsync(PatientChargePolicy.Create(request.DefaultPriceListId, request.DefaultTaxCodeId), cancellationToken);
        else
        {
            policy.Configure(request.DefaultPriceListId, request.DefaultTaxCodeId);
            unitOfWork.Repository<PatientChargePolicy>().Update(policy);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Credit on return --------------------------------------------------------------------------

/// <summary>
/// Credits the quantity returned after invoicing. One customer credit note is raised against the invoice for the
/// returned quantity of every given charge at what that quantity was billed for -- the invoice line's gross value
/// per unit, tax included -- and the ordinary credit-note posting takes back revenue and output tax in proportion.
///
/// <para>The charges are moved from "credit due" to "credited" before the note is saved, so the two persist in the
/// one save the credit-note handler makes; if the note is refused they are put back and nothing was written.</para>
/// </summary>
internal static class PatientChargeCredits
{
    public static async Task<Result<Guid>> CreditAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider clock,
        Guid salesInvoiceId, IReadOnlyList<PatientCharge> charges, Guid fiscalPeriodId, DateOnly entryDate, CancellationToken cancellationToken)
    {
        var due = charges.Where(c => c.CreditDueQuantity > 0).ToList();

        if (due.Count == 0)
            return Result.Failure<Guid>(Error.Validation("PatientCharges.NothingToCredit", "There is no returned quantity waiting to be credited."));

        var invoice = await dbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == salesInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.NotFound("PatientCharges.InvoiceNotFound", $"Sales invoice '{salesInvoiceId}' was not found."));

        if (invoice.Status is not (SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid))
            return Result.Failure<Guid>(Error.Validation(
                "PatientCharges.InvoiceNotPosted",
                $"Invoice {invoice.Number} is {invoice.Status}; a credit note needs a posted invoice. Cancel the draft to reopen its charges, or post it first."));

        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        var quantities = due.Select(c => c.CreditDueQuantity).ToList();
        var amount = 0m;

        foreach (var charge in due)
        {
            var line = invoice.Lines.FirstOrDefault(l => l.ItemId == charge.ItemId);

            if (line is null || line.Quantity <= 0)
                return Result.Failure<Guid>(Error.Validation(
                    "PatientCharges.InvoiceLineNotFound", $"Invoice {invoice.Number} has no line for the returned item."));

            amount += rounding.Line.Round(charge.CreditDueQuantity * line.LineTotal / line.Quantity);
        }

        for (var i = 0; i < due.Count; i++)
            due[i].ApplyCredit(quantities[i]);

        var issued = await new IssueCustomerCreditNoteCommandHandler(dbContext, unitOfWork, clock).Handle(
            new IssueCustomerCreditNoteCommand(salesInvoiceId, amount, fiscalPeriodId, entryDate, "Returned patient charges"),
            cancellationToken);

        if (issued.IsFailure)
        {
            for (var i = 0; i < due.Count; i++)
                due[i].UndoCredit(quantities[i]);

            return Result.Failure<Guid>(issued.FirstError);
        }

        foreach (var charge in due)
            charge.RecordCreditNote(issued.Value);

        return Result.Success(issued.Value);
    }
}

/// <summary>
/// Credits the returns still waiting on <paramref name="SalesInvoiceId"/>: the ones the automatic credit could not issue
/// (the invoice was still a draft, no period was open, or it was already settled past the credit).
/// </summary>
public sealed record CreditReturnedPatientChargesCommand(Guid SalesInvoiceId, Guid FiscalPeriodId, DateOnly CreditDate)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:patient-charges:credit";
}

public sealed class CreditReturnedPatientChargesCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<CreditReturnedPatientChargesCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreditReturnedPatientChargesCommand request, CancellationToken cancellationToken)
    {
        var charges = await dbContext.PatientCharges
            .Where(c => c.SalesInvoiceId == request.SalesInvoiceId && c.Status == PatientChargeStatus.Invoiced && c.CreditDueQuantity > 0)
            .ToListAsync(cancellationToken);

        var credited = await PatientChargeCredits.CreditAsync(
            dbContext, unitOfWork, clock, request.SalesInvoiceId, charges, request.FiscalPeriodId, request.CreditDate, cancellationToken);

        if (credited.IsFailure)
            return credited;

        // The note and the credited quantities were saved together; this records which note on the charges.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return credited;
    }
}
