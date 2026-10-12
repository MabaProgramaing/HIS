using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Billing.Customers.Commands.LinkCustomerToPatient;
using GreenLand.Application.Features.Billing.PatientCharges;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelSalesInvoice;
using GreenLand.Application.Features.Pharmacy.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Billing.PatientCharges;

/// <summary>The Pharmacy -> Billing charge bridge (spec §41): a dispensed line becomes an open patient charge, a
/// return takes quantity off it, and the open charges of a visit are priced from a price list and invoiced.</summary>
public class PatientChargeBridgeTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 3, 2);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeInboxGuard _inbox = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _patientId = Guid.NewGuid();
    private readonly Guid _encounterId = Guid.NewGuid();

    private readonly Guid _customerId;
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _priceListId;
    private readonly Guid _pricedItemId;
    private readonly Guid _unpricedItemId;
    private readonly Guid _vatId;

    public PatientChargeBridgeTests()
    {
        var db = _fixture.DbContext;

        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("PAT1", "Patient Account", null, 0m, 0);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "Q1", new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Pharmacy Revenue", AccountType.Revenue, isPostingAccount: true);
        var outputTax = Account.Create("2200", "Output Tax", AccountType.Liability, isPostingAccount: true);
        var vat = TaxCode.Create("VAT16", "Standard VAT", 16m, new DateOnly(2026, 1, 1), null);
        var category = ItemCategory.Create("MED", "Medication");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var priced = Item.Create("PARA500", "Paracetamol 500mg", category.Id, uom.Id);
        var unpriced = Item.Create("RARE1", "Rare Medication", category.Id, uom.Id);
        var priceList = PriceList.Create("PHARMACY", "Pharmacy Prices", currency.Id);
        priceList.AddLine(priced.Id, 2.50m, 0m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        db.Currencies.Add(currency);
        db.Customers.Add(customer);
        db.FiscalYears.Add(fiscalYear);
        db.FiscalPeriods.Add(fiscalPeriod);
        db.Accounts.AddRange(receivable, revenue, outputTax);
        db.TaxCodes.Add(vat);
        db.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, receivable.Id, revenue.Id, outputTax.Id));
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(uom);
        db.Items.AddRange(priced, unpriced);
        db.PriceLists.Add(priceList);
        db.SaveChanges();

        _customerId = customer.Id;
        _fiscalPeriodId = fiscalPeriod.Id;
        _priceListId = priceList.Id;
        _pricedItemId = priced.Id;
        _unpricedItemId = unpriced.Id;
        _vatId = vat.Id;

        db.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    private PharmacyChargeCaptureHandler Capture() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _inbox, _clock, NullLogger<PharmacyChargeCaptureHandler>.Instance);

    private InvoicePatientChargesCommandHandler Invoicer() => new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private IntegrationEventNotification Charged(Guid lineId, Guid itemId, decimal quantity, Guid? eventId = null, Guid? patientId = null) =>
        new(new IntegrationEvent(
            eventId ?? Guid.NewGuid(), PharmacyEventTypes.DispenseLineCharged, 1, new DateTimeOffset(2026, 3, 2, 9, 0, 0, TimeSpan.Zero),
            "DispenseLine", lineId, Guid.NewGuid(),
            new Dictionary<string, string>
            {
                ["dispenseId"] = Guid.NewGuid().ToString(),
                ["patientId"] = (patientId ?? _patientId).ToString(),
                ["encounterId"] = _encounterId.ToString(),
                ["inventoryItemId"] = itemId.ToString(),
                ["quantity"] = quantity.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

    private IntegrationEventNotification Reversed(Guid lineId, Guid itemId, decimal quantity) =>
        new(new IntegrationEvent(
            Guid.NewGuid(), PharmacyEventTypes.DispenseLineChargeReversed, 1, new DateTimeOffset(2026, 3, 3, 9, 0, 0, TimeSpan.Zero),
            "DispenseLine", lineId, Guid.NewGuid(),
            new Dictionary<string, string>
            {
                ["dispenseLineId"] = lineId.ToString(),
                ["patientId"] = _patientId.ToString(),
                ["encounterId"] = _encounterId.ToString(),
                ["inventoryItemId"] = itemId.ToString(),
                ["quantity"] = quantity.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

    private async Task<Guid> CaptureAsync(Guid itemId, decimal quantity)
    {
        var lineId = Guid.NewGuid();
        await Capture().Handle(Charged(lineId, itemId, quantity), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return lineId;
    }

    private Task<GreenLand.Application.Common.Models.Result<Guid>> InvoiceAsync() =>
        Invoicer().Handle(
            new InvoicePatientChargesCommand(_fiscalPeriodId, Day, CustomerId: _customerId, PriceListId: _priceListId, EncounterId: _encounterId),
            CancellationToken.None);

    [Fact]
    public async Task ADispensedLine_BecomesOneOpenCharge_NoMatterHowOftenItsEventIsDelivered()
    {
        var lineId = Guid.NewGuid();

        await Capture().Handle(Charged(lineId, _pricedItemId, 3m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // A redelivery, and a distinct event for the same line: both are the same charge.
        await Capture().Handle(Charged(lineId, _pricedItemId, 3m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var charge = await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync();
        Assert.Equal(PatientChargeStatus.Open, charge.Status);
        Assert.Equal(lineId, charge.SourceId);
        Assert.Equal(_patientId, charge.PatientId);
        Assert.Equal(_encounterId, charge.EncounterId);
        Assert.Equal(3m, charge.Quantity);
    }

    [Fact]
    public async Task AReturnBeforeInvoicing_ShrinksTheCharge_AndAFullReturnWithdrawsIt()
    {
        var lineId = await CaptureAsync(_pricedItemId, 5m);

        await Capture().Handle(Reversed(lineId, _pricedItemId, 2m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var shrunk = await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync();
        Assert.Equal(3m, shrunk.Quantity);
        Assert.Equal(PatientChargeStatus.Open, shrunk.Status);

        await Capture().Handle(Reversed(lineId, _pricedItemId, 3m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var withdrawn = await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync();
        Assert.Equal(PatientChargeStatus.Reversed, withdrawn.Status);
        Assert.Equal(0m, withdrawn.Quantity);
    }

    [Fact]
    public async Task OpenCharges_AreInvoicedPerItem_AtThePriceListPrice_AndMarkedInvoiced()
    {
        await CaptureAsync(_pricedItemId, 2m);
        await CaptureAsync(_pricedItemId, 3m);

        var result = await InvoiceAsync();

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines).SingleAsync(i => i.Id == result.Value);
        var line = Assert.Single(invoice.Lines);
        Assert.Equal(_pricedItemId, line.ItemId);
        Assert.Equal(5m, line.Quantity);
        Assert.Equal(2.50m, line.UnitPrice);
        Assert.Equal(12.50m, invoice.Amount);

        var charges = await _fixture.DbContext.PatientCharges.AsNoTracking().ToListAsync();
        Assert.All(charges, c =>
        {
            Assert.Equal(PatientChargeStatus.Invoiced, c.Status);
            Assert.Equal(invoice.Id, c.SalesInvoiceId);
        });

        // Nothing is left to bill twice.
        var again = await InvoiceAsync();
        Assert.Equal("PatientCharges.NothingToInvoice", again.FirstError.Code);
    }

    [Fact]
    public async Task AnItemThePriceListDoesNotPrice_StopsTheInvoice_AndLeavesEveryChargeOpen()
    {
        await CaptureAsync(_pricedItemId, 1m);
        await CaptureAsync(_unpricedItemId, 1m);

        var result = await InvoiceAsync();

        Assert.Equal("PatientCharges.ItemNotPriced", result.FirstError.Code);
        Assert.Contains("RARE1", result.FirstError.Message);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.All(await _fixture.DbContext.PatientCharges.AsNoTracking().ToListAsync(), c => Assert.Equal(PatientChargeStatus.Open, c.Status));
        Assert.Empty(await _fixture.DbContext.SalesInvoices.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task AReturnAfterInvoicing_LeavesTheInvoiceAlone_AndRecordsTheCreditDue()
    {
        var lineId = await CaptureAsync(_pricedItemId, 4m);
        var invoiceId = (await InvoiceAsync()).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        await Capture().Handle(Reversed(lineId, _pricedItemId, 1m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var charge = await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync();
        Assert.Equal(PatientChargeStatus.Invoiced, charge.Status);
        Assert.Equal(4m, charge.Quantity);
        Assert.Equal(1m, charge.CreditDueQuantity);
        Assert.Equal(invoiceId, charge.SalesInvoiceId);
    }

    [Fact]
    public async Task CancellingTheDraftInvoice_ReopensItsCharges()
    {
        await CaptureAsync(_pricedItemId, 2m);
        var invoiceId = (await InvoiceAsync()).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var cancelled = await new CancelSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CancelSalesInvoiceCommand(invoiceId), CancellationToken.None);

        Assert.True(cancelled.IsSuccess, cancelled.IsFailure ? cancelled.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var charge = await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync();
        Assert.Equal(PatientChargeStatus.Open, charge.Status);
        Assert.Null(charge.SalesInvoiceId);

        // And they can be billed again.
        Assert.True((await InvoiceAsync()).IsSuccess);
    }

    // ---- default price list and the patient's own account -----------------------------------------

    private async Task SetDefaultPriceListAsync(Guid? priceListId)
    {
        var result = await new SetPatientChargePolicyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SetPatientChargePolicyCommand(priceListId), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Patient> AddPatientAsync()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        return patient;
    }

    private async Task CapturePatientChargeAsync(Guid patientId, decimal quantity)
    {
        await Capture().Handle(Charged(Guid.NewGuid(), _pricedItemId, quantity, patientId: patientId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Task<GreenLand.Application.Common.Models.Result<Guid>> InvoiceToPatientAccountAsync() =>
        Invoicer().Handle(new InvoicePatientChargesCommand(_fiscalPeriodId, Day, EncounterId: _encounterId), CancellationToken.None);

    [Fact]
    public async Task WithNoPriceListNamed_TheDefaultPriceListPricesTheCharges()
    {
        await SetDefaultPriceListAsync(_priceListId);
        await CaptureAsync(_pricedItemId, 2m);

        var result = await Invoicer().Handle(
            new InvoicePatientChargesCommand(_fiscalPeriodId, Day, CustomerId: _customerId, EncounterId: _encounterId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines).SingleAsync(i => i.Id == result.Value);
        Assert.Equal(2.50m, invoice.Lines.Single().UnitPrice);
    }

    [Fact]
    public async Task WithNoPriceListNamedAndNoDefault_InvoicingIsRefused()
    {
        await CaptureAsync(_pricedItemId, 2m);

        var result = await Invoicer().Handle(
            new InvoicePatientChargesCommand(_fiscalPeriodId, Day, CustomerId: _customerId, EncounterId: _encounterId), CancellationToken.None);

        Assert.Equal("PatientCharges.NoPriceList", result.FirstError.Code);
    }

    [Fact]
    public async Task ADefaultPriceListMustExistAndBeActive()
    {
        var result = await new SetPatientChargePolicyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SetPatientChargePolicyCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("PatientCharges.InvalidPriceList", result.FirstError.Code);
    }

    [Fact]
    public async Task WithNoCustomerNamed_ThePatientsOwnAccountIsCreatedFromTheirRecord_AndReusedAfterwards()
    {
        await SetDefaultPriceListAsync(_priceListId);
        var patient = await AddPatientAsync();
        await CapturePatientChargeAsync(patient.Id, 2m);

        var first = await InvoiceToPatientAccountAsync();

        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var account = await _fixture.DbContext.Customers.AsNoTracking().SingleAsync(c => c.PatientId == patient.Id);
        Assert.Equal($"PAT-{patient.Mrn}".ToUpperInvariant(), account.Code);
        Assert.Equal("Amina Haddad", account.Name);
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == first.Value);
        Assert.Equal(account.Id, invoice.CustomerId);

        // A later visit bills the same account rather than making another.
        await CapturePatientChargeAsync(patient.Id, 1m);
        var second = await InvoiceToPatientAccountAsync();
        Assert.True(second.IsSuccess, second.IsFailure ? second.FirstError.Message : null);
        Assert.Equal(1, await _fixture.DbContext.Customers.CountAsync(c => c.PatientId == patient.Id));
    }

    [Fact]
    public async Task AnAccountAlreadyLinkedToThePatient_IsUsedInstead()
    {
        await SetDefaultPriceListAsync(_priceListId);
        var patient = await AddPatientAsync();
        var linked = await new LinkCustomerToPatientCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new LinkCustomerToPatientCommand(_customerId, patient.Id), CancellationToken.None);
        Assert.True(linked.IsSuccess, linked.IsFailure ? linked.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        await CapturePatientChargeAsync(patient.Id, 1m);

        var result = await InvoiceToPatientAccountAsync();

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == result.Value);
        Assert.Equal(_customerId, invoice.CustomerId);
        Assert.Equal(1, await _fixture.DbContext.Customers.CountAsync());
    }

    [Fact]
    public async Task ChargesOfSeveralPatients_NeedACustomerNamed_AndCreateNoAccount()
    {
        await SetDefaultPriceListAsync(_priceListId);
        await CapturePatientChargeAsync(Guid.NewGuid(), 1m);
        await CapturePatientChargeAsync(Guid.NewGuid(), 1m);

        var result = await InvoiceToPatientAccountAsync();

        Assert.Equal("PatientCharges.MixedPatients", result.FirstError.Code);
        Assert.Equal(1, await _fixture.DbContext.Customers.CountAsync());
    }

    [Fact]
    public async Task AnInvoiceThatCannotBePriced_CreatesNoPatientAccount()
    {
        await SetDefaultPriceListAsync(_priceListId);
        var patient = await AddPatientAsync();
        await Capture().Handle(Charged(Guid.NewGuid(), _unpricedItemId, 1m, patientId: patient.Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await InvoiceToPatientAccountAsync();

        Assert.Equal("PatientCharges.ItemNotPriced", result.FirstError.Code);
        Assert.Equal(1, await _fixture.DbContext.Customers.CountAsync());
    }

    // ---- default tax code ---------------------------------------------------------------------------

    [Fact]
    public async Task TheDefaultTaxCode_IsAppliedToEveryLine_WhenInvoicingNamesNone()
    {
        var set = await new SetPatientChargePolicyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SetPatientChargePolicyCommand(_priceListId, _vatId), CancellationToken.None);
        Assert.True(set.IsSuccess, set.IsFailure ? set.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        await CaptureAsync(_pricedItemId, 2m);

        var result = await Invoicer().Handle(
            new InvoicePatientChargesCommand(_fiscalPeriodId, Day, CustomerId: _customerId, EncounterId: _encounterId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines).SingleAsync(i => i.Id == result.Value);
        Assert.Equal(_vatId, invoice.Lines.Single().TaxCodeId);
        Assert.Equal(0.80m, invoice.TaxTotal);
        Assert.Equal(5.80m, invoice.Amount);
    }

    [Fact]
    public async Task ANamedTaxCode_WinsOverTheDefault()
    {
        await SetDefaultPriceListAsync(_priceListId);
        await CaptureAsync(_pricedItemId, 1m);

        var result = await Invoicer().Handle(
            new InvoicePatientChargesCommand(_fiscalPeriodId, Day, CustomerId: _customerId, EncounterId: _encounterId, TaxCodeId: _vatId),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines).SingleAsync(i => i.Id == result.Value);
        Assert.Equal(_vatId, invoice.Lines.Single().TaxCodeId);
    }

    [Fact]
    public async Task ADefaultTaxCodeMustExistAndBeActive()
    {
        var result = await new SetPatientChargePolicyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SetPatientChargePolicyCommand(null, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("PatientCharges.InvalidTaxCode", result.FirstError.Code);
    }

    // ---- credit note on return ----------------------------------------------------------------------

    private async Task<Guid> PostedInvoiceForAsync(Guid lineId, decimal quantity)
    {
        await Capture().Handle(Charged(lineId, _pricedItemId, quantity), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var invoiceId = (await InvoiceAsync()).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var invoice = await _fixture.DbContext.SalesInvoices.Include(i => i.Lines).SingleAsync(i => i.Id == invoiceId);
        invoice.MarkPosted(Guid.NewGuid());
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        return invoiceId;
    }

    [Fact]
    public async Task AReturnOnAPostedInvoice_IsCreditedAtOnce_AtWhatThatQuantityWasBilledFor()
    {
        var lineId = Guid.NewGuid();
        var invoiceId = await PostedInvoiceForAsync(lineId, 4m);

        await Capture().Handle(Reversed(lineId, _pricedItemId, 1m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var charge = await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync();
        Assert.Equal(0m, charge.CreditDueQuantity);
        Assert.Equal(1m, charge.CreditedQuantity);
        Assert.NotNull(charge.CreditNoteId);

        var note = await _fixture.DbContext.CustomerCreditNotes.AsNoTracking().SingleAsync();
        Assert.Equal(charge.CreditNoteId, note.Id);
        Assert.Equal(invoiceId, note.SalesInvoiceId);
        Assert.Equal(2.50m, note.Amount);

        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId);
        Assert.Equal(2.50m, invoice.AmountCredited);
    }

    [Fact]
    public async Task AReturnOnADraftInvoice_StaysCreditDue_UntilItIsPostedAndCredited()
    {
        var lineId = await CaptureAsync(_pricedItemId, 4m);
        var invoiceId = (await InvoiceAsync()).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        await Capture().Handle(Reversed(lineId, _pricedItemId, 1m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(1m, (await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync()).CreditDueQuantity);
        Assert.Empty(await _fixture.DbContext.CustomerCreditNotes.AsNoTracking().ToListAsync());

        var credit = new CreditReturnedPatientChargesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var refused = await credit.Handle(new CreditReturnedPatientChargesCommand(invoiceId, _fiscalPeriodId, Day), CancellationToken.None);
        Assert.Equal("PatientCharges.InvoiceNotPosted", refused.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(1m, (await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync()).CreditDueQuantity);

        var invoice = await _fixture.DbContext.SalesInvoices.Include(i => i.Lines).SingleAsync(i => i.Id == invoiceId);
        invoice.MarkPosted(Guid.NewGuid());
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var credited = await credit.Handle(new CreditReturnedPatientChargesCommand(invoiceId, _fiscalPeriodId, Day), CancellationToken.None);

        Assert.True(credited.IsSuccess, credited.IsFailure ? credited.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        var charge = await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync();
        Assert.Equal(0m, charge.CreditDueQuantity);
        Assert.Equal(1m, charge.CreditedQuantity);
        Assert.Equal(credited.Value, charge.CreditNoteId);
    }

    [Fact]
    public async Task APostedInvoiceWhoseReturnCannotBeCredited_KeepsTheReturnAsCreditDue()
    {
        var lineId = Guid.NewGuid();
        await PostedInvoiceForAsync(lineId, 2m);

        // Returned in a month with no open fiscal period: nothing can be posted, so it stays flagged.
        var late = new IntegrationEventNotification(new IntegrationEvent(
            Guid.NewGuid(), PharmacyEventTypes.DispenseLineChargeReversed, 1, new DateTimeOffset(2026, 9, 3, 9, 0, 0, TimeSpan.Zero),
            "DispenseLine", lineId, Guid.NewGuid(),
            new Dictionary<string, string> { ["dispenseLineId"] = lineId.ToString(), ["quantity"] = "1" }));

        await Capture().Handle(late, CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var charge = await _fixture.DbContext.PatientCharges.AsNoTracking().SingleAsync();
        Assert.Equal(1m, charge.CreditDueQuantity);
        Assert.Null(charge.CreditNoteId);
        Assert.Empty(await _fixture.DbContext.CustomerCreditNotes.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task APatientCanHaveOnlyOneAccount()
    {
        var patient = await AddPatientAsync();
        var other = Customer.Create("PAT2", "Second Account", null, 0m, 0);
        _fixture.DbContext.Customers.Add(other);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new LinkCustomerToPatientCommandHandler(_fixture.DbContext, _fixture.UnitOfWork);
        Assert.True((await handler.Handle(new LinkCustomerToPatientCommand(_customerId, patient.Id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var conflict = await handler.Handle(new LinkCustomerToPatientCommand(other.Id, patient.Id), CancellationToken.None);

        Assert.Equal("Customer.PatientAlreadyLinked", conflict.FirstError.Code);
    }
}
