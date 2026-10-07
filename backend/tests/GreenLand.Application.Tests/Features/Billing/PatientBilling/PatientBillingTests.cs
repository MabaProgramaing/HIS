using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Application.Features.Billing.PostingRules;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Emr.Appointments.Commands;
using GreenLand.Application.Features.Emr.Encounters.Commands.OpenEncounter;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;
using MediatR;

namespace GreenLand.Application.Tests.Features.Billing.PatientBilling;

public class PatientBillingTests : IDisposable
{
    // Monday 5 October 2026, 10:00 in Palestine (UTC+3).
    private static readonly DateTimeOffset Now = new(2026, 10, 5, 7, 0, 0, TimeSpan.Zero);

    /// <summary>Runs the billing commands the patient-billing handlers delegate to through their real handlers.</summary>
    private sealed class BillingSender(SqliteInMemoryFixture fixture, MutableDateTimeProvider clock) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            object result = request switch
            {
                CreateSalesInvoiceCommand c => await new CreateSalesInvoiceCommandHandler(fixture.UnitOfWork, fixture.DbContext).Handle(c, cancellationToken),
                PostSalesInvoiceCommand c => await new PostSalesInvoiceCommandHandler(fixture.DbContext, fixture.UnitOfWork, clock, new FakeCurrentUserService())
                    .Handle(c, cancellationToken),
                RecordCustomerPaymentCommand c => await new RecordCustomerPaymentCommandHandler(fixture.DbContext, fixture.UnitOfWork, clock)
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
    private readonly BillingSender _sender;
    private readonly Guid _patientId;
    private readonly Guid _orthoId;
    private readonly Guid _cashAccountId;
    private readonly Guid _consultationId;
    private readonly Guid _dressingId;

    public PatientBillingTests()
    {
        _sender = new BillingSender(_fixture, _clock);
        var db = _fixture.DbContext;
        ClinicalReferenceSeeder.SeedAsync(db).GetAwaiter().GetResult();

        var patient = Patient.Create(PersonName.Create("Omar", "Khalil"), new DateOnly(1985, 1, 1), BiologicalSex.Male);
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "October", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Patient Revenue", AccountType.Revenue, isPostingAccount: true);
        var cash = Account.Create("1010", "Cashier Till", AccountType.Asset, isPostingAccount: true, isCashAccount: true);

        db.Currencies.Add(Currency.Create("ILS", "Israeli Shekel", "₪", 2, isBaseCurrency: true));
        db.Patients.Add(patient);
        db.FiscalYears.Add(year);
        db.FiscalPeriods.Add(period);
        db.Accounts.AddRange(receivable, revenue, cash);
        db.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, receivable.Id, revenue.Id, null));
        db.SaveChanges();

        var catalogId = db.ClinicalCatalogs.Single(c => c.Code == "department").Id;
        _orthoId = db.ClinicalCatalogItems.Single(i => i.CatalogId == catalogId && i.Code == "ORTHO").Id;

        var consultation = BillableService.Create("CONS-ORTHO", "Orthopedic consultation", "كشفية عظام", BillableServiceCategory.Consultation, 100m, _orthoId);
        var dressing = BillableService.Create("DRESSING", "Wound dressing", "غيار جرح", BillableServiceCategory.Nursing, 35m);
        db.BillableServices.AddRange(consultation, dressing);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _patientId = patient.Id;
        _cashAccountId = cash.Id;
        _consultationId = consultation.Id;
        _dressingId = dressing.Id;
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task<Guid> OpenVisit(Guid? departmentItemId)
    {
        var handler = new OpenEncounterCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, new NullPhysicianStatus());
        var result = await handler.Handle(
            new OpenEncounterCommand(_patientId, EncounterType.Outpatient, "Follow-up", "Main", null, null, null, null, departmentItemId),
            CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private async Task<PatientBillingDto> Billing() =>
        (await new GetPatientBillingQueryHandler(_fixture.DbContext, _clock).Handle(new GetPatientBillingQuery(_patientId), CancellationToken.None)).Value;

    private async Task<Result<PatientInvoiceResultDto>> Invoice(IReadOnlyList<Guid> chargeIds)
    {
        var result = await new InvoicePatientChargesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, _sender)
            .Handle(new InvoicePatientChargesCommand(_patientId, chargeIds), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    [Fact]
    public async Task OpeningAVisit_ChargesItsDepartmentsConsultationFee_Once()
    {
        var visitId = await OpenVisit(_orthoId);

        var charge = Assert.Single((await Billing()).Charges);
        Assert.Equal(visitId, charge.EncounterId);
        Assert.Equal(100m, charge.Amount);
        Assert.Equal("Pending", charge.Status);
        Assert.True(charge.Automatic);
        Assert.Equal(VisitCharges.ConsultationKey(visitId), _fixture.DbContext.PatientCharges.Single().SourceKey);
    }

    [Fact]
    public async Task AVisitWithoutAPricedDepartment_ChargesNothing()
    {
        await OpenVisit(null);
        Assert.Empty((await Billing()).Charges);
    }

    [Fact]
    public async Task CompletingTheAppointment_LinksTheVisitsCharges()
    {
        var start = new DateTimeOffset(2026, 10, 5, 10, 0, 0, TimeSpan.FromHours(3));
        var provider = AppUser.Create("dr.ahmad", "hash", PersonName.Create("Ahmad", "Hassan"), ContactInfo.Create("a@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);
        var appointment = Appointment.Book(_patientId, provider.Id, _orthoId, "Orthopedics", start, start.AddMinutes(15), new DateOnly(2026, 10, 5));
        _fixture.DbContext.Appointments.Add(appointment);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var visitId = await OpenVisit(_orthoId);
        var completed = await new CompleteAppointmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new CompleteAppointmentCommand(appointment.Id, visitId), CancellationToken.None);
        Assert.True(completed.IsSuccess, completed.IsFailure ? completed.FirstError.Message : null);

        var charge = Assert.Single((await Billing()).Charges);
        Assert.Equal(appointment.Id, charge.AppointmentId);

        // The day board shows where the appointment's money stands.
        var day = new DateOnly(2026, 10, 5);
        async Task<string?> BoardStatus() =>
            Assert.Single((await new GreenLand.Application.Features.Emr.Appointments.Queries.ListAppointmentsQueryHandler(_fixture.DbContext)
                .Handle(new GreenLand.Application.Features.Emr.Appointments.Queries.ListAppointmentsQuery(day, day), CancellationToken.None)).Value)
                .BillingStatus;

        Assert.Equal("Unbilled", await BoardStatus());
        var invoiced = await Invoice([charge.Id]);
        Assert.Equal("Due", await BoardStatus());

        await new RecordPatientPaymentCommandHandler(_fixture.DbContext, _clock, _sender)
            .Handle(new RecordPatientPaymentCommand(_patientId, invoiced.Value.InvoiceId!.Value, 100m, _cashAccountId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal("Paid", await BoardStatus());
    }

    [Fact]
    public async Task InvoicingCharges_OpensThePatientsAccount_PostsTheInvoice_AndTakesPayment()
    {
        var visitId = await OpenVisit(_orthoId);
        var added = await new AddPatientChargeCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new AddPatientChargeCommand(_patientId, _dressingId, 2, visitId), CancellationToken.None);
        Assert.True(added.IsSuccess, added.IsFailure ? added.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var before = await Billing();
        Assert.Equal(170m, before.PendingAmount);
        Assert.True(before.HasOpenFiscalPeriod);
        Assert.Equal(_cashAccountId, Assert.Single(before.CashAccounts).Id);

        var invoiced = await Invoice([.. before.Charges.Select(c => c.Id)]);
        Assert.True(invoiced.IsSuccess, invoiced.IsFailure ? invoiced.FirstError.Message : null);
        Assert.True(invoiced.Value.Posted, invoiced.Value.NotPostedReason);
        Assert.Equal(170m, invoiced.Value.Amount);

        var customer = _fixture.DbContext.Customers.Single();
        Assert.Equal(_patientId, customer.PatientId);

        var after = await Billing();
        Assert.All(after.Charges, c => Assert.Equal("Invoiced", c.Status));
        Assert.All(after.Charges, c => Assert.Equal(invoiced.Value.Number, c.InvoiceNumber));
        Assert.Equal(0m, after.PendingAmount);
        Assert.Equal(170m, after.OutstandingBalance);

        var paid = await new RecordPatientPaymentCommandHandler(_fixture.DbContext, _clock, _sender)
            .Handle(new RecordPatientPaymentCommand(_patientId, invoiced.Value.InvoiceId!.Value, 170m, _cashAccountId), CancellationToken.None);
        Assert.True(paid.IsSuccess, paid.IsFailure ? paid.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(0m, (await Billing()).OutstandingBalance);
    }

    [Fact]
    public async Task APartlyPaidInvoice_StaysOwed_AndTakesTheRestLater()
    {
        await OpenVisit(_orthoId);
        var invoiced = await Invoice([(await Billing()).Charges.Single().Id]);
        var pay = new RecordPatientPaymentCommandHandler(_fixture.DbContext, _clock, _sender);

        Assert.True((await pay.Handle(new RecordPatientPaymentCommand(_patientId, invoiced.Value.InvoiceId!.Value, 40m, _cashAccountId), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(60m, (await Billing()).OutstandingBalance);

        var rest = await pay.Handle(new RecordPatientPaymentCommand(_patientId, invoiced.Value.InvoiceId!.Value, 60m, _cashAccountId), CancellationToken.None);
        Assert.True(rest.IsSuccess, rest.IsFailure ? rest.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(0m, (await Billing()).OutstandingBalance);
    }

    [Fact]
    public async Task Overpaying_IsRefused()
    {
        await OpenVisit(_orthoId);
        var invoiced = await Invoice([(await Billing()).Charges.Single().Id]);

        var paid = await new RecordPatientPaymentCommandHandler(_fixture.DbContext, _clock, _sender)
            .Handle(new RecordPatientPaymentCommand(_patientId, invoiced.Value.InvoiceId!.Value, 150m, _cashAccountId), CancellationToken.None);

        Assert.Equal("PatientBilling.Overpayment", paid.FirstError.Code);
    }

    [Fact]
    public async Task CancellingADraftInvoice_PutsItsChargesBackToPending()
    {
        await OpenVisit(_orthoId);
        var chargeId = (await Billing()).Charges.Single().Id;
        var drafted = await new InvoicePatientChargesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, _sender)
            .Handle(new InvoicePatientChargesCommand(_patientId, [chargeId], Post: false), CancellationToken.None);
        Assert.False(drafted.Value.Posted);
        _fixture.DbContext.ChangeTracker.Clear();

        var cancelled = await new CancelSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CancelSalesInvoiceCommand(drafted.Value.InvoiceId!.Value), CancellationToken.None);
        Assert.True(cancelled.IsSuccess, cancelled.IsFailure ? cancelled.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var charge = (await Billing()).Charges.Single();
        Assert.Equal("Pending", charge.Status);
        Assert.Null(charge.SalesInvoiceId);
    }

    [Fact]
    public async Task VoidedCharges_AreNeverInvoiced_AndNeedACodedReason()
    {
        await OpenVisit(_orthoId);
        var chargeId = (await Billing()).Charges.Single().Id;
        var catalogId = _fixture.DbContext.ClinicalCatalogs.Single(c => c.Code == "reason-charge-void").Id;
        var waived = _fixture.DbContext.ClinicalCatalogItems.Single(i => i.CatalogId == catalogId && i.Code == "WAIVED").Id;

        var voided = await new VoidPatientChargeCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new VoidPatientChargeCommand(chargeId, waived), CancellationToken.None);
        Assert.True(voided.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal("PatientBilling.NotPending", (await Invoice([chargeId])).FirstError.Code);
        Assert.Equal("Waived (exempt / charity)", (await Billing()).Charges.Single().VoidReason);
    }

    [Fact]
    public async Task WithoutAnOpenFiscalPeriod_InvoicingSaysWhatToSetUp()
    {
        await OpenVisit(_orthoId);
        _clock.UtcNow = new DateTimeOffset(2026, 11, 5, 7, 0, 0, TimeSpan.Zero);

        var result = await Invoice([(await Billing()).Charges.Single().Id]);

        Assert.Equal(VisitCharges.NoOpenPeriod.Code, result.FirstError.Code);
        Assert.False((await Billing()).HasOpenFiscalPeriod);
    }

    [Fact]
    public async Task OnlyOneActiveConsultationFee_PerDepartment()
    {
        var duplicate = await new CreateBillableServiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateBillableServiceCommand("CONS-ORTHO-2", "Second ortho fee", null, BillableServiceCategory.Consultation, 80m, _orthoId),
            CancellationToken.None);

        Assert.Equal("BillableService.Duplicate", duplicate.FirstError.Code);
    }

    private sealed class NullPhysicianStatus : GreenLand.Application.Common.Interfaces.IPhysicianClinicalStatusProvider
    {
        public Task<GreenLand.Application.Common.Interfaces.PhysicianClinicalStatus?> GetAsync(Guid employeeId, CancellationToken cancellationToken) =>
            Task.FromResult<GreenLand.Application.Common.Interfaces.PhysicianClinicalStatus?>(null);
    }
}
