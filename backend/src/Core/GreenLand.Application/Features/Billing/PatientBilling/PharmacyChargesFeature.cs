using System.Globalization;
using FluentValidation;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PriceLists.Queries.GetItemPrice;
using GreenLand.Application.Features.Billing.Rounding;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;
using GreenLand.Application.Features.Pharmacy.Integration;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Billing.PatientBilling;

// --- DTOs -----------------------------------------------------------------------------------------

/// <summary>One charge in the billing office's cross-patient worklist.</summary>
public sealed record PatientChargeListItemDto(
    Guid Id, Guid PatientId, string? Mrn, string? PatientName, string? Code, string Description, string Category,
    decimal OriginalQuantity, decimal Quantity, decimal UnitPrice, decimal Amount, bool IsPriced, string Status,
    Guid? EncounterId, DateTimeOffset ChargedAt, Guid? SalesInvoiceId, string? InvoiceNumber,
    decimal CreditDueQuantity, decimal CreditedQuantity, Guid? CreditNoteId, bool Automatic);

public sealed record PatientChargePolicyDto(Guid? DefaultPriceListId, Guid? DefaultTaxCodeId);

// --- requests -------------------------------------------------------------------------------------

public sealed record ListPatientChargesQuery(
    Guid? PatientId = null, PatientChargeStatus? Status = null, BillableServiceCategory? Category = null, bool CreditDueOnly = false)
    : IQuery<Result<IReadOnlyList<PatientChargeListItemDto>>>, IRequirePermission
{
    public const int MaxRows = 1000;

    public string PermissionCode => PatientBillingPermissions.Read;
}

public sealed record GetPatientChargePolicyQuery : IQuery<Result<PatientChargePolicyDto>>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Read;
}

/// <summary>Sets the price list dispensed medication is priced from and the tax code its invoice lines carry; null clears each.</summary>
public sealed record SetPatientChargePolicyCommand(Guid? DefaultPriceListId, Guid? DefaultTaxCodeId = null)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.ManageServices;
}

/// <summary>
/// Credits the medication returned after <paramref name="SalesInvoiceId"/> was invoiced and still waiting: the
/// returns the automatic credit could not issue (the invoice was a draft, no period was open, or it was paid).
/// </summary>
public sealed record CreditReturnedPatientChargesCommand(Guid SalesInvoiceId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Write;
}

public sealed class SetPatientChargePolicyCommandValidator : AbstractValidator<SetPatientChargePolicyCommand>
{
    public SetPatientChargePolicyCommandValidator()
    {
        RuleFor(x => x.DefaultPriceListId).NotEqual(Guid.Empty).When(x => x.DefaultPriceListId is not null);
        RuleFor(x => x.DefaultTaxCodeId).NotEqual(Guid.Empty).When(x => x.DefaultTaxCodeId is not null);
    }
}

public sealed class CreditReturnedPatientChargesCommandValidator : AbstractValidator<CreditReturnedPatientChargesCommand>
{
    public CreditReturnedPatientChargesCommandValidator() => RuleFor(x => x.SalesInvoiceId).NotEmpty();
}

// --- shared rules ---------------------------------------------------------------------------------

/// <summary>Prices dispensed medication from the patient price list (<see cref="PatientChargePolicy.DefaultPriceListId"/>).</summary>
public static class PharmacyChargePricing
{
    public static Task<PatientChargePolicy?> PolicyAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken) =>
        dbContext.PatientChargePolicies.AsNoTracking().FirstOrDefaultAsync(cancellationToken);

    /// <summary>The item's price on <paramref name="date"/>, or null when there is no active list or it has no price.</summary>
    public static async Task<decimal?> PriceAsync(
        IApplicationDbContext dbContext, PatientChargePolicy? policy, Guid itemId, decimal quantity, DateOnly date, CancellationToken cancellationToken)
    {
        if (policy?.DefaultPriceListId is not { } priceListId
            || !await dbContext.PriceLists.AsNoTracking().AnyAsync(p => p.Id == priceListId && p.IsActive, cancellationToken))
            return null;

        var price = await new GetItemPriceQueryHandler(dbContext).Handle(new GetItemPriceQuery(priceListId, itemId, quantity, date), cancellationToken);

        return price.IsSuccess ? price.Value.Price : null;
    }

    /// <summary>
    /// Prices the unpriced charges among <paramref name="charges"/> as of <paramref name="date"/>; fails, naming
    /// the items, when any is still unpriced -- a medication is never billed at zero by omission.
    /// </summary>
    public static async Task<Result> PriceAllAsync(
        IApplicationDbContext dbContext, IReadOnlyCollection<PatientCharge> charges, DateOnly date, CancellationToken cancellationToken)
    {
        var unpriced = charges.Where(c => !c.IsPriced).ToList();

        if (unpriced.Count == 0)
            return Result.Success();

        var policy = await PolicyAsync(dbContext, cancellationToken);
        var missing = new List<string>();

        foreach (var charge in unpriced)
        {
            var price = charge.InventoryItemId is { } itemId
                ? await PriceAsync(dbContext, policy, itemId, charge.Quantity, date, cancellationToken)
                : null;

            if (price is { } unitPrice)
                charge.SetPrice(unitPrice);
            else
                missing.Add(charge.Description);
        }

        return missing.Count == 0
            ? Result.Success()
            : Result.Failure(Error.Validation(
                "PatientBilling.NotPriced",
                $"The patient price list has no price on {date:yyyy-MM-dd} for: {string.Join(", ", missing.Distinct())}. "
                + "Price them in Billing → Price lists (or set the default list in Patient charges) and invoice again."));
    }
}

/// <summary>
/// Credits returned medication: one customer credit note against the invoice for the returned quantity of every
/// given charge at what its invoice line billed per unit, tax included; the credit-note posting takes back revenue
/// and output tax in proportion. Quantities move from "credit due" to "credited" before the note's own save, so
/// both persist together; a refused note puts them back.
/// </summary>
internal static class PatientChargeCredits
{
    public static async Task<Result<Guid>> CreditAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider clock,
        Guid salesInvoiceId, IReadOnlyList<PatientCharge> charges, Guid fiscalPeriodId, DateOnly entryDate, CancellationToken cancellationToken)
    {
        var due = charges.Where(c => c.CreditDueQuantity > 0 && c.SalesInvoiceId == salesInvoiceId).ToList();

        if (due.Count == 0)
            return Result.Failure<Guid>(Error.Validation("PatientBilling.NothingToCredit", "There is no returned quantity waiting to be credited."));

        var invoice = await dbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == salesInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.NotFound("PatientBilling.InvoiceNotFound", $"Sales invoice '{salesInvoiceId}' was not found."));

        if (!PatientInvoices.IsPayable(invoice.Status))
            return Result.Failure<Guid>(Error.Validation(
                "PatientBilling.InvoiceNotPosted",
                $"Invoice {invoice.Number} is {invoice.Status}; a credit note needs a posted invoice. Post it first, or cancel the draft to reopen its charges."));

        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        var quantities = due.Select(c => c.CreditDueQuantity).ToList();
        var amount = 0m;

        foreach (var charge in due)
        {
            var line = invoice.Lines.FirstOrDefault(l => l.LineNumber == charge.InvoiceLineNumber);

            if (line is null)
                return Result.Failure<Guid>(Error.Validation(
                    "PatientBilling.InvoiceLineNotFound", $"Invoice {invoice.Number} has no line for '{charge.Description}'."));

            amount += rounding.Line.Round(charge.CreditDueQuantity * line.LineTotal / charge.Quantity);
        }

        for (var i = 0; i < due.Count; i++)
            due[i].ApplyCredit(quantities[i]);

        var issued = await new IssueCustomerCreditNoteCommandHandler(dbContext, unitOfWork, clock).Handle(
            new IssueCustomerCreditNoteCommand(salesInvoiceId, amount, fiscalPeriodId, entryDate, $"Medication returned - invoice {invoice.Number}"),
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

// --- the Pharmacy -> Billing bridge ---------------------------------------------------------------

/// <summary>
/// The Billing end of the pharmacy charge bridge (spec §41). Pharmacy stages <c>Pharmacy.DispenseLine.Charged.v1</c>
/// once per dispensed line and prices nothing; this records what was handed to whom as a pending
/// <see cref="PatientCharge"/>, priced from the patient price list when it can be and otherwise left waiting for a
/// price, so a charge is never lost because no list was ready. A return (<c>ChargeReversed</c>) shrinks a pending
/// charge, or -- once invoiced -- makes the returned quantity due for a credit note, issued straight away when the
/// invoice is posted and a period is open.
///
/// <para>The outbox is at-least-once: the inbox guard is checked first, and the charge's unique
/// <see cref="PatientCharge.SourceKey"/> (the dispense line) is the second line of defence.</para>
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
            returnedAfterInvoicing = await ReturnAsync(message, cancellationToken);

        // Recorded before anything saves, so the charge change, the inbox row and a credit note that follows all
        // commit together: a redelivery after a crash finds the inbox row and does nothing twice.
        await inboxGuard.MarkProcessedAsync(messageId, InboxSource, message.EventType, cancellationToken: cancellationToken);

        if (returnedAfterInvoicing is { CreditDueQuantity: > 0, SalesInvoiceId: { } invoiceId })
        {
            var entryDate = Emr.Appointments.ClinicClock.LocalDate(message.OccurredAt);
            var period = await VisitCharges.OpenPeriodAsync(dbContext, entryDate, cancellationToken);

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
            || !TryGuid(message, "inventoryItemId", out var itemId)
            || !TryQuantity(message, out var quantity)
            || quantity <= 0)
        {
            logger.LogWarning("Pharmacy charge event {EventId} could not be read; no patient charge was captured.", message.EventId);
            return;
        }

        var lineId = message.AggregateId;
        var key = PatientCharge.PharmacyDispenseLineKey(lineId);

        if (await dbContext.PatientCharges.AsNoTracking().AnyAsync(c => c.SourceKey == key, cancellationToken))
            return;

        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == itemId)
            .Select(i => new { i.Code, i.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
        {
            logger.LogWarning("Pharmacy charge event {EventId} names item {ItemId}, which does not exist.", message.EventId, itemId);
            return;
        }

        Guid? encounterId = TryGuid(message, "encounterId", out var visit)
            && await dbContext.Encounters.AsNoTracking().AnyAsync(e => e.Id == visit && e.PatientId == patientId, cancellationToken)
                ? visit
                : null;

        var policy = await PharmacyChargePricing.PolicyAsync(dbContext, cancellationToken);
        var price = await PharmacyChargePricing.PriceAsync(
            dbContext, policy, itemId, quantity, Emr.Appointments.ClinicClock.LocalDate(message.OccurredAt), cancellationToken);

        var charge = PatientCharge.CaptureDispensed(patientId, encounterId, itemId, item.Name, quantity, price, message.OccurredAt, lineId);

        if (encounterId is { } encounter)
        {
            var appointmentId = await dbContext.Appointments.AsNoTracking()
                .Where(a => a.EncounterId == encounter)
                .Select(a => (Guid?)a.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (appointmentId is { } appointment)
                charge.LinkAppointment(appointment);
        }

        dbContext.PatientCharges.Add(charge);
    }

    /// <summary>Returns the charge when the return landed on an invoiced one, so a credit can follow.</summary>
    private async Task<PatientCharge?> ReturnAsync(IntegrationEvent message, CancellationToken cancellationToken)
    {
        // The reversal names the same dispense line the charge was keyed by -- correlation is by identity.
        var lineId = TryGuid(message, "dispenseLineId", out var named) ? named : message.AggregateId;

        if (!TryQuantity(message, out var quantity) || quantity <= 0)
        {
            logger.LogWarning("Pharmacy charge reversal {EventId} could not be read; nothing was taken off.", message.EventId);
            return null;
        }

        var key = PatientCharge.PharmacyDispenseLineKey(lineId);
        var charge = await dbContext.PatientCharges.FirstOrDefaultAsync(c => c.SourceKey == key, cancellationToken);

        if (charge is null)
        {
            logger.LogWarning(
                "Pharmacy charge reversal {EventId} names dispense line {LineId}, which has no captured charge.", message.EventId, lineId);
            return null;
        }

        charge.ApplyReturn(quantity, message.OccurredAt);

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

// --- handlers -------------------------------------------------------------------------------------

public sealed class ListPatientChargesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPatientChargesQuery, Result<IReadOnlyList<PatientChargeListItemDto>>>
{
    public async Task<Result<IReadOnlyList<PatientChargeListItemDto>>> Handle(ListPatientChargesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PatientCharges.AsNoTracking();

        if (request.PatientId is { } patientId)
            query = query.Where(c => c.PatientId == patientId);

        if (request.Status is { } status)
            query = query.Where(c => c.Status == status);

        if (request.Category is { } category)
            query = query.Where(c => c.Category == category);

        if (request.CreditDueOnly)
            query = query.Where(c => c.CreditDueQuantity > 0);

        // The newest rows by Id (time-ordered GUID v7): SQLite, which the tests run on, cannot order by a DateTimeOffset.
        var charges = (await query.OrderByDescending(c => c.Id).Take(ListPatientChargesQuery.MaxRows).ToListAsync(cancellationToken))
            .OrderByDescending(c => c.ChargedAt)
            .ToList();

        var codes = await PatientChargeCodes.LoadAsync(dbContext, charges, cancellationToken);

        var patientIds = charges.Select(c => c.PatientId).Distinct().ToList();
        var patients = await dbContext.Patients.AsNoTracking()
            .Where(p => patientIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Mrn, p.Name.FirstName, p.Name.LastName })
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var invoiceIds = charges.Select(c => c.SalesInvoiceId).OfType<Guid>().Distinct().ToList();
        var invoiceNumbers = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => invoiceIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Number, cancellationToken);

        return Result.Success<IReadOnlyList<PatientChargeListItemDto>>(
        [
            .. charges.Select(c =>
            {
                var patient = patients.GetValueOrDefault(c.PatientId);
                return new PatientChargeListItemDto(
                    c.Id, c.PatientId, patient?.Mrn, patient is null ? null : $"{patient.FirstName} {patient.LastName}".Trim(),
                    codes.GetValueOrDefault(c.Id)?.Code, c.Description, c.Category.ToString(),
                    c.OriginalQuantity, c.Quantity, c.UnitPrice, c.Amount, c.IsPriced, c.Status.ToString(),
                    c.EncounterId, c.ChargedAt, c.SalesInvoiceId, c.SalesInvoiceId is { } id ? invoiceNumbers.GetValueOrDefault(id) : null,
                    c.CreditDueQuantity, c.CreditedQuantity, c.CreditNoteId, c.SourceKey is not null);
            }),
        ]);
    }
}

/// <summary>The code and Arabic name a charge shows: its service's, or for dispensed medication its item's.</summary>
internal static class PatientChargeCodes
{
    public sealed record ChargeCode(string Code, string? NameAr, Guid? RevenueAccountId);

    public static async Task<IReadOnlyDictionary<Guid, ChargeCode>> LoadAsync(
        IApplicationDbContext dbContext, IReadOnlyCollection<PatientCharge> charges, CancellationToken cancellationToken)
    {
        var serviceIds = charges.Select(c => c.BillableServiceId).OfType<Guid>().Distinct().ToList();
        var itemIds = charges.Select(c => c.InventoryItemId).OfType<Guid>().Distinct().ToList();

        var services = await dbContext.BillableServices.AsNoTracking()
            .Where(s => serviceIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => new ChargeCode(s.Code, s.NameAr, s.RevenueAccountId), cancellationToken);

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => new ChargeCode(i.Code, i.ArabicName, null), cancellationToken);

        var codes = new Dictionary<Guid, ChargeCode>();

        foreach (var charge in charges)
        {
            var code = charge.BillableServiceId is { } serviceId ? services.GetValueOrDefault(serviceId)
                : charge.InventoryItemId is { } itemId ? items.GetValueOrDefault(itemId)
                : null;

            if (code is not null)
                codes[charge.Id] = code;
        }

        return codes;
    }
}

public sealed class GetPatientChargePolicyQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPatientChargePolicyQuery, Result<PatientChargePolicyDto>>
{
    public async Task<Result<PatientChargePolicyDto>> Handle(GetPatientChargePolicyQuery request, CancellationToken cancellationToken)
    {
        var policy = await PharmacyChargePricing.PolicyAsync(dbContext, cancellationToken);

        return Result.Success(new PatientChargePolicyDto(policy?.DefaultPriceListId, policy?.DefaultTaxCodeId));
    }
}

public sealed class SetPatientChargePolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetPatientChargePolicyCommand, Result>
{
    public async Task<Result> Handle(SetPatientChargePolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.DefaultPriceListId is { } priceListId
            && !await dbContext.PriceLists.AsNoTracking().AnyAsync(p => p.Id == priceListId && p.IsActive, cancellationToken))
            return Result.Failure(Error.Validation("PatientBilling.InvalidPriceList", "The price list does not exist or is deactivated."));

        if (request.DefaultTaxCodeId is { } taxCodeId
            && !await dbContext.TaxCodes.AsNoTracking().AnyAsync(t => t.Id == taxCodeId && t.IsActive, cancellationToken))
            return Result.Failure(Error.Validation("PatientBilling.InvalidTaxCode", "The tax code does not exist or is deactivated."));

        var policy = await dbContext.PatientChargePolicies.FirstOrDefaultAsync(cancellationToken);

        if (policy is null)
        {
            await unitOfWork.Repository<PatientChargePolicy>().AddAsync(
                PatientChargePolicy.Create(request.DefaultPriceListId, request.DefaultTaxCodeId), cancellationToken);
        }
        else
        {
            policy.Configure(request.DefaultPriceListId, request.DefaultTaxCodeId);
            unitOfWork.Repository<PatientChargePolicy>().Update(policy);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class CreditReturnedPatientChargesCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<CreditReturnedPatientChargesCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreditReturnedPatientChargesCommand request, CancellationToken cancellationToken)
    {
        var today = Emr.Appointments.ClinicClock.LocalDate(clock.UtcNow);
        var period = await VisitCharges.OpenPeriodAsync(dbContext, today, cancellationToken);

        if (period is null)
            return Result.Failure<Guid>(VisitCharges.NoOpenPeriod);

        var charges = await dbContext.PatientCharges
            .Where(c => c.SalesInvoiceId == request.SalesInvoiceId && c.Status == PatientChargeStatus.Invoiced && c.CreditDueQuantity > 0)
            .ToListAsync(cancellationToken);

        var credited = await PatientChargeCredits.CreditAsync(
            dbContext, unitOfWork, clock, request.SalesInvoiceId, charges, period.Id, today, cancellationToken);

        if (credited.IsFailure)
            return credited;

        // The note and the credited quantities were saved together; this records which note on the charges.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return credited;
    }
}
