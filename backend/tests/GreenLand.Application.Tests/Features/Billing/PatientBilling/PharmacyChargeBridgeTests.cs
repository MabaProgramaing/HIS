using System.Globalization;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Pharmacy.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Billing.PatientBilling;

/// <summary>
/// The Pharmacy -> Billing charge bridge (spec §41): a dispensed line becomes a pending medication charge priced from
/// the patient price list, a return shrinks it before invoicing and is credited after, and invoicing refuses to bill
/// a medication the list does not price.
/// </summary>
public class PharmacyChargeBridgeTests : IDisposable
{
    // Monday 5 October 2026, 10:00 in Palestine (UTC+3).
    private static readonly DateTimeOffset Now = new(2026, 10, 5, 7, 0, 0, TimeSpan.Zero);

    private sealed class BillingSender(SqliteInMemoryFixture fixture, MutableDateTimeProvider clock) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            object result = request switch
            {
                CreateSalesInvoiceCommand c => await new CreateSalesInvoiceCommandHandler(fixture.UnitOfWork, fixture.DbContext).Handle(c, cancellationToken),
                PostSalesInvoiceCommand c => await new PostSalesInvoiceCommandHandler(fixture.DbContext, fixture.UnitOfWork, clock, new FakeCurrentUserService())
                    .Handle(c, cancellationToken),
                _ => throw new NotSupportedException(request.GetType().Name),
            };
            return (TResponse)result;
        }

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Now);
    private readonly FakeInboxGuard _inbox = new();
    private readonly BillingSender _sender;
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _priceListId;
    private readonly Guid _pricedItemId;
    private readonly Guid _unpricedItemId;

    public PharmacyChargeBridgeTests()
    {
        _sender = new BillingSender(_fixture, _clock);
        var db = _fixture.DbContext;

        var currency = Currency.Create("ILS", "Israeli Shekel", "₪", 2, isBaseCurrency: true);
        var patient = Patient.Create(PersonName.Create("Omar", "Khalil"), new DateOnly(1985, 1, 1), BiologicalSex.Male);
        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", Now);
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "October", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Patient Revenue", AccountType.Revenue, isPostingAccount: true);
        var outputTax = Account.Create("2200", "Output Tax", AccountType.Liability, isPostingAccount: true);
        var vat = TaxCode.Create("VAT16", "Standard VAT", 16m, new DateOnly(2026, 1, 1), null);
        var category = ItemCategory.Create("MED", "Medication");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var priced = Item.Create("PARA500", "Paracetamol 500mg", category.Id, uom.Id);
        var unpriced = Item.Create("RARE1", "Rare Medication", category.Id, uom.Id);
        var priceList = PriceList.Create("PHARMACY", "Pharmacy Prices", currency.Id);
        priceList.AddLine(priced.Id, 2.50m, 0m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        db.Currencies.Add(currency);
        db.Patients.Add(patient);
        db.Encounters.Add(encounter);
        db.FiscalYears.Add(year);
        db.FiscalPeriods.Add(period);
        db.Accounts.AddRange(receivable, revenue, outputTax);
        db.TaxCodes.Add(vat);
        db.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, receivable.Id, revenue.Id, outputTax.Id));
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(uom);
        db.Items.AddRange(priced, unpriced);
        db.PriceLists.Add(priceList);
        db.PatientChargePolicies.Add(PatientChargePolicy.Create(priceList.Id, vat.Id));
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _patientId = patient.Id;
        _encounterId = encounter.Id;
        _priceListId = priceList.Id;
        _pricedItemId = priced.Id;
        _unpricedItemId = unpriced.Id;
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private PharmacyChargeCaptureHandler Bridge() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _inbox, _clock, NullLogger<PharmacyChargeCaptureHandler>.Instance);

    private IntegrationEventNotification Charged(Guid lineId, Guid itemId, decimal quantity) =>
        new(new IntegrationEvent(
            Guid.NewGuid(), PharmacyEventTypes.DispenseLineCharged, 1, Now, "DispenseLine", lineId, Guid.NewGuid(),
            new Dictionary<string, string>
            {
                ["dispenseId"] = Guid.NewGuid().ToString(),
                ["patientId"] = _patientId.ToString(),
                ["encounterId"] = _encounterId.ToString(),
                ["inventoryItemId"] = itemId.ToString(),
                ["quantity"] = quantity.ToString(CultureInfo.InvariantCulture),
            }));

    private IntegrationEventNotification Returned(Guid lineId, Guid itemId, decimal quantity) =>
        new(new IntegrationEvent(
            Guid.NewGuid(), PharmacyEventTypes.DispenseLineChargeReversed, 1, Now.AddHours(2), "DispenseLine", lineId, Guid.NewGuid(),
            new Dictionary<string, string>
            {
                ["dispenseLineId"] = lineId.ToString(),
                ["patientId"] = _patientId.ToString(),
                ["encounterId"] = _encounterId.ToString(),
                ["inventoryItemId"] = itemId.ToString(),
                ["quantity"] = quantity.ToString(CultureInfo.InvariantCulture),
            }));

    private async Task Deliver(IntegrationEventNotification notification)
    {
        await Bridge().Handle(notification, CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<(Guid LineId, PatientCharge Charge)> Dispense(Guid itemId, decimal quantity)
    {
        var lineId = Guid.NewGuid();
        await Deliver(Charged(lineId, itemId, quantity));
        var key = PatientCharge.PharmacyDispenseLineKey(lineId);
        return (lineId, await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync(c => c.SourceKey == key));
    }

    private async Task<Result<PatientInvoiceResultDto>> Invoice(IReadOnlyList<Guid> chargeIds, bool post = true)
    {
        var result = await new InvoicePatientChargesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, _sender)
            .Handle(new InvoicePatientChargesCommand(_patientId, chargeIds, post), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    private Task<PatientCharge> Reload(Guid chargeId) => _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync(c => c.Id == chargeId);

    [Fact]
    public async Task ADispensedLine_BecomesOnePricedMedicationCharge_HoweverOftenItIsDelivered()
    {
        var lineId = Guid.NewGuid();
        var notification = Charged(lineId, _pricedItemId, 3m);

        await Deliver(notification);
        await Deliver(notification);
        await Deliver(Charged(lineId, _pricedItemId, 3m));

        var charge = await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync();
        Assert.Equal(PatientChargeStatus.Pending, charge.Status);
        Assert.Equal(BillableServiceCategory.Pharmacy, charge.Category);
        Assert.Equal(_pricedItemId, charge.InventoryItemId);
        Assert.Null(charge.BillableServiceId);
        Assert.Equal(_encounterId, charge.EncounterId);
        Assert.Equal("Paracetamol 500mg", charge.Description);
        Assert.True(charge.IsPriced);
        Assert.Equal(2.50m, charge.UnitPrice);
        Assert.Equal(3m, charge.OriginalQuantity);
        Assert.Equal(7.50m, charge.Amount);
    }

    [Fact]
    public async Task AMedicationTheListDoesNotPrice_WaitsForAPrice_AndStopsTheInvoiceUntilItHasOne()
    {
        var (_, charge) = await Dispense(_unpricedItemId, 1m);
        Assert.False(charge.IsPriced);

        var refused = await Invoice([charge.Id]);

        Assert.Equal("PatientBilling.NotPriced", refused.FirstError.Code);
        Assert.Contains("Rare Medication", refused.FirstError.Message);
        Assert.Equal(PatientChargeStatus.Pending, (await Reload(charge.Id)).Status);
        Assert.Empty(_fixture.DbContext.SalesInvoices);

        var list = await _fixture.DbContext.PriceLists.SingleAsync(p => p.Id == _priceListId);
        _fixture.DbContext.PriceListLines.Add(list.AddLine(_unpricedItemId, 40m, 0m, new DateOnly(2026, 1, 1), null));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var invoiced = await Invoice([charge.Id]);

        Assert.True(invoiced.IsSuccess, invoiced.IsFailure ? invoiced.FirstError.Message : null);
        var priced = await Reload(charge.Id);
        Assert.Equal(PatientChargeStatus.Invoiced, priced.Status);
        Assert.Equal(40m, priced.UnitPrice);
    }

    [Fact]
    public async Task AMedicationLine_CarriesTheItem_AndThePatientChargeTaxCode()
    {
        var (_, charge) = await Dispense(_pricedItemId, 2m);

        var result = await Invoice([charge.Id]);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines).SingleAsync();
        var line = Assert.Single(invoice.Lines);
        Assert.Equal(_pricedItemId, line.ItemId);
        Assert.NotNull(line.TaxCodeId);
        Assert.Equal(5.80m, invoice.Amount);
        Assert.Equal(1, (await Reload(charge.Id)).InvoiceLineNumber);
    }

    [Fact]
    public async Task AReturnBeforeInvoicing_ShrinksTheCharge_AndAFullReturnVoidsIt()
    {
        var (lineId, charge) = await Dispense(_pricedItemId, 5m);

        await Deliver(Returned(lineId, _pricedItemId, 2m));
        var shrunk = await Reload(charge.Id);
        Assert.Equal(PatientChargeStatus.Pending, shrunk.Status);
        Assert.Equal(3m, shrunk.Quantity);
        Assert.Equal(5m, shrunk.OriginalQuantity);

        await Deliver(Returned(lineId, _pricedItemId, 3m));
        var voided = await Reload(charge.Id);
        Assert.Equal(PatientChargeStatus.Voided, voided.Status);
        Assert.Equal(PatientCharge.ReturnedReason, voided.VoidReason);
    }

    [Fact]
    public async Task AReturnAfterAPostedInvoice_IsCreditedAtWhatItsLineBilled()
    {
        var (lineId, charge) = await Dispense(_pricedItemId, 2m);
        var invoiced = await Invoice([charge.Id]);
        Assert.True(invoiced.Value.Posted, invoiced.Value.NotPostedReason);

        await Deliver(Returned(lineId, _pricedItemId, 1m));

        var credited = await Reload(charge.Id);
        Assert.Equal(0m, credited.CreditDueQuantity);
        Assert.Equal(1m, credited.CreditedQuantity);
        Assert.NotNull(credited.CreditNoteId);

        var note = await _fixture.DbContext.CustomerCreditNotes.AsNoTracking().SingleAsync();
        Assert.Equal(2.90m, note.Amount);
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync();
        Assert.Equal(2.90m, invoice.Balance);
    }

    [Fact]
    public async Task AReturnOnADraftInvoice_WaitsAsCreditDue_UntilTheInvoiceIsPosted()
    {
        var (lineId, charge) = await Dispense(_pricedItemId, 2m);
        var invoiced = await Invoice([charge.Id], post: false);
        var invoiceId = invoiced.Value.InvoiceId!.Value;

        await Deliver(Returned(lineId, _pricedItemId, 2m));
        Assert.Equal(2m, (await Reload(charge.Id)).CreditDueQuantity);

        var handler = new CreditReturnedPatientChargesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var refused = await handler.Handle(new CreditReturnedPatientChargesCommand(invoiceId), CancellationToken.None);
        Assert.Equal("PatientBilling.InvoiceNotPosted", refused.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await _sender.Send(new PostSalesInvoiceCommand(invoiceId));
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new CreditReturnedPatientChargesCommand(invoiceId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        var charged = await Reload(charge.Id);
        Assert.Equal(0m, charged.CreditDueQuantity);
        Assert.Equal(2m, charged.CreditedQuantity);
        Assert.Equal(result.Value, charged.CreditNoteId);
        Assert.Equal(0m, (await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync()).Balance);
    }

    [Fact]
    public async Task TheWorklist_ShowsMedicationAcrossPatients_WithItsItemCode()
    {
        await Dispense(_pricedItemId, 1m);
        await Dispense(_unpricedItemId, 1m);

        var result = await new ListPatientChargesQueryHandler(_fixture.DbContext)
            .Handle(new ListPatientChargesQuery(Category: BillableServiceCategory.Pharmacy), CancellationToken.None);

        Assert.Equal(2, result.Value.Count);
        Assert.Contains(result.Value, c => c.Code == "RARE1" && !c.IsPriced);
        Assert.All(result.Value, c => Assert.NotNull(c.Mrn));
    }

    [Fact]
    public async Task ThePolicy_RefusesADeactivatedPriceList()
    {
        var list = await _fixture.DbContext.PriceLists.SingleAsync(p => p.Id == _priceListId);
        list.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new SetPatientChargePolicyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SetPatientChargePolicyCommand(_priceListId), CancellationToken.None);

        Assert.Equal("PatientBilling.InvalidPriceList", result.FirstError.Code);
    }

    [Fact]
    public void AService_CannotBeCategorisedAsPharmacy()
    {
        var result = new CreateBillableServiceCommandValidator()
            .Validate(new CreateBillableServiceCommand("MED-1", "Medication", null, BillableServiceCategory.Pharmacy, 10m));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateBillableServiceCommand.Category));
    }
}
