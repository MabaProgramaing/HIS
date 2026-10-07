using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Features.Billing.Insurance;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Application.Features.Billing.PostingRules;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;
using MediatR;

namespace GreenLand.Application.Tests.Features.Billing.PatientBilling;

/// <summary>
/// Health insurance: a plan's coverage %, approvals, per-visit co-pay and annual ceiling split each charge
/// between the patient's invoice and the payer's claim; claims are invoiced to the payer and settled.
/// </summary>
public class InsuranceTests : IDisposable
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
                RecordCustomerPaymentCommand c => await new RecordCustomerPaymentCommandHandler(fixture.DbContext, fixture.UnitOfWork, clock)
                    .Handle(c, cancellationToken),
                IssueCustomerCreditNoteCommand c => await new IssueCustomerCreditNoteCommandHandler(fixture.DbContext, fixture.UnitOfWork, clock)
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
    private readonly Guid _visitId;
    private readonly Guid _cashAccountId;
    private readonly Guid _consultationId;
    private readonly Guid _dressingId;
    private readonly Guid _labId;

    public InsuranceTests()
    {
        _sender = new BillingSender(_fixture, _clock);
        var db = _fixture.DbContext;
        ClinicalReferenceSeeder.SeedAsync(db).GetAwaiter().GetResult();

        var patient = Patient.Create(PersonName.Create("Omar", "Khalil"), new DateOnly(1985, 1, 1), BiologicalSex.Male);
        var visit = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main", Now);
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "October", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Patient Revenue", AccountType.Revenue, isPostingAccount: true);
        var cash = Account.Create("1010", "Cashier Till", AccountType.Asset, isPostingAccount: true, isCashAccount: true);

        db.Currencies.Add(Currency.Create("ILS", "Israeli Shekel", "₪", 2, isBaseCurrency: true));
        db.Patients.Add(patient);
        db.Encounters.Add(visit);
        db.FiscalYears.Add(year);
        db.FiscalPeriods.Add(period);
        db.Accounts.AddRange(receivable, revenue, cash);
        db.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, receivable.Id, revenue.Id, null));

        var consultation = BillableService.Create("CONS", "Consultation", "كشفية", BillableServiceCategory.Consultation, 100m);
        var dressing = BillableService.Create("DRESSING", "Wound dressing", "غيار جرح", BillableServiceCategory.Nursing, 35m);
        var lab = BillableService.Create("LAB-CBC", "Complete blood count", "صورة دم كاملة", BillableServiceCategory.Laboratory, 60m);
        db.BillableServices.AddRange(consultation, dressing, lab);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _patientId = patient.Id;
        _visitId = visit.Id;
        _cashAccountId = cash.Id;
        _consultationId = consultation.Id;
        _dressingId = dressing.Id;
        _labId = lab.Id;
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private static void Ok(Result result) => Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

    private async Task<Guid> Payer(string code = "MOH", InsurancePayerKind kind = InsurancePayerKind.Government)
    {
        var result = await new CreateInsurancePayerCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreateInsurancePayerCommand(code, "Ministry of Health", "وزارة الصحة", kind), CancellationToken.None);
        Ok(result);
        return result.Value;
    }

    private async Task<Guid> Plan(Guid payerId, decimal copay, decimal? cap, params CoverageInput[] coverage)
    {
        var result = await new CreatePayerPlanCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreatePayerPlanCommand(payerId, $"PLAN-{Guid.NewGuid():N}"[..12], "Standard", "أساسي", copay, cap, coverage), CancellationToken.None);
        Ok(result);
        return result.Value;
    }

    private async Task Enrol(Guid planId, string member = "MOH-123456")
    {
        Ok(await new SetPatientInsuranceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SetPatientInsuranceCommand(_patientId, planId, member, new DateOnly(2026, 1, 1), null), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>MOH plan: consultation 80%, nursing 50%, lab 100% with approval; 20 co-pay per visit.</summary>
    private async Task<Guid> EnrolInStandardPlan(decimal copay = 20m, decimal? cap = null)
    {
        var planId = await Plan(await Payer(), copay, cap,
            new CoverageInput(BillableServiceCategory.Consultation, 80m, false),
            new CoverageInput(BillableServiceCategory.Nursing, 50m, false),
            new CoverageInput(BillableServiceCategory.Laboratory, 100m, true));
        await Enrol(planId);
        return planId;
    }

    private async Task<Guid> Charge(Guid serviceId, Guid? visitId = null)
    {
        var result = await new AddPatientChargeCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new AddPatientChargeCommand(_patientId, serviceId, 1, visitId ?? _visitId), CancellationToken.None);
        Ok(result);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private async Task<PatientBillingDto> Billing() =>
        (await new GetPatientBillingQueryHandler(_fixture.DbContext, _clock).Handle(new GetPatientBillingQuery(_patientId), CancellationToken.None)).Value;

    private async Task<PatientInvoiceResultDto> Invoice(bool post, params Guid[] chargeIds)
    {
        var result = await new InvoicePatientChargesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, _sender)
            .Handle(new InvoicePatientChargesCommand(_patientId, chargeIds, post), CancellationToken.None);
        Ok(result);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private PatientCharge Stored(Guid id) => _fixture.DbContext.PatientCharges.Single(c => c.Id == id);

    [Fact]
    public async Task CoverageAndCopay_SplitTheVisitBetweenThePatientAndThePayer()
    {
        await EnrolInStandardPlan();
        var consultation = await Charge(_consultationId);
        var dressing = await Charge(_dressingId);

        // Preview: consultation 100 -> payer 80 less the 20 co-pay = 60; dressing 35 -> payer 17.50.
        var billing = await Billing();
        Assert.NotNull(billing.Insurance);
        Assert.True(billing.Insurance!.InForce);
        Assert.Equal(60m, billing.Charges.Single(c => c.Id == consultation).InsurerShare);
        Assert.Equal(40m, billing.Charges.Single(c => c.Id == consultation).PatientShare);
        Assert.Equal(17.50m, billing.Charges.Single(c => c.Id == dressing).InsurerShare);
        Assert.Equal(57.50m, billing.PendingAmount);
        Assert.Equal(77.50m, billing.PendingInsurerAmount);

        var invoice = await Invoice(true, consultation, dressing);

        Assert.True(invoice.Posted, invoice.NotPostedReason);
        Assert.Equal(57.50m, invoice.Amount);
        Assert.Equal(77.50m, invoice.InsurerAmount);
        Assert.Equal(60m, Stored(consultation).InsurerShare);
        Assert.Equal(20m, Stored(consultation).CopayAmount);
        Assert.Equal("Unclaimed", (await Billing()).Charges.Single(c => c.Id == consultation).ClaimStatus);
    }

    [Fact]
    public async Task TheCopay_IsTakenOncePerVisit_EvenAcrossInvoices()
    {
        await EnrolInStandardPlan();
        var first = await Charge(_consultationId);
        await Invoice(true, first);

        var second = await Charge(_dressingId);
        await Invoice(true, second);

        Assert.Equal(20m, Stored(first).CopayAmount);
        Assert.Equal(0m, Stored(second).CopayAmount);
        Assert.Equal(17.50m, Stored(second).InsurerShare);
    }

    [Fact]
    public async Task ACategoryNeedingApproval_IsSelfPay_UntilTheApprovalNumberIsRecorded()
    {
        await EnrolInStandardPlan(copay: 0);
        var lab = await Charge(_labId);

        var before = (await Billing()).Charges.Single();
        Assert.True(before.NeedsApproval);
        Assert.Equal(0m, before.InsurerShare);

        Ok(await new SetChargeApprovalCommandHandler(_fixture.UnitOfWork).Handle(new SetChargeApprovalCommand(lab, "APR-7781"), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        var after = (await Billing()).Charges.Single();
        Assert.False(after.NeedsApproval);
        Assert.Equal(60m, after.InsurerShare);
        Assert.Equal(0m, after.PatientShare);
    }

    [Fact]
    public async Task AChargeThePayerCoversInFull_RaisesNoPatientInvoice()
    {
        await EnrolInStandardPlan(copay: 0);
        var lab = await Charge(_labId);
        Ok(await new SetChargeApprovalCommandHandler(_fixture.UnitOfWork).Handle(new SetChargeApprovalCommand(lab, "APR-1"), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Invoice(true, lab);

        Assert.Null(result.InvoiceId);
        Assert.Equal(60m, result.InsurerAmount);
        Assert.Equal(PatientChargeStatus.Invoiced, Stored(lab).Status);
        Assert.Null(Stored(lab).SalesInvoiceId);
        Assert.Empty(_fixture.DbContext.SalesInvoices);
    }

    [Fact]
    public async Task TheAnnualCeiling_LimitsWhatThePayerPaysInTheYear()
    {
        await EnrolInStandardPlan(copay: 0, cap: 100m);
        var otherVisit = Encounter.Create(_patientId, EncounterType.Outpatient, "Review", "Main", Now);
        _fixture.DbContext.Encounters.Add(otherVisit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var first = await Charge(_consultationId);
        await Invoice(true, first);
        var second = await Charge(_consultationId, otherVisit.Id);
        await Invoice(true, second);

        Assert.Equal(80m, Stored(first).InsurerShare);
        Assert.Equal(20m, Stored(second).InsurerShare);
        Assert.Equal(100m, (await Billing()).Insurance!.UsedThisYear);
    }

    [Fact]
    public async Task ASelfPayPatient_IsInvoicedForEverything()
    {
        var charge = await Charge(_consultationId);
        var result = await Invoice(true, charge);

        Assert.Equal(100m, result.Amount);
        Assert.Equal(0m, result.InsurerAmount);
        Assert.Null((await Billing()).Insurance);
    }

    [Fact]
    public async Task EnrollingAgain_EndsThePreviousPolicy()
    {
        var planId = await EnrolInStandardPlan();
        await Enrol(planId, "MOH-999");

        var policies = _fixture.DbContext.PatientInsurances.Where(p => p.PatientId == _patientId).ToList();
        Assert.Equal(2, policies.Count);
        Assert.Equal("MOH-999", Assert.Single(policies, p => p.IsActive).MemberNumber);
    }

    [Fact]
    public async Task AClaim_IsInvoicedToThePayer_SettledWithARejection_AndPaid()
    {
        await EnrolInStandardPlan();
        var consultation = await Charge(_consultationId);
        var dressing = await Charge(_dressingId);
        await Invoice(true, consultation, dressing);
        var payerId = _fixture.DbContext.InsurancePayers.Single().Id;

        var unclaimed = Assert.Single((await new ListUnclaimedSharesQueryHandler(_fixture.DbContext)
            .Handle(new ListUnclaimedSharesQuery(), CancellationToken.None)).Value);
        Assert.Equal(77.50m, unclaimed.Amount);

        var created = await new CreateClaimBatchCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreateClaimBatchCommand(payerId, new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31)), CancellationToken.None);
        Ok(created);
        _fixture.DbContext.ChangeTracker.Clear();

        var submitted = await new SubmitClaimBatchCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, _sender)
            .Handle(new SubmitClaimBatchCommand(created.Value), CancellationToken.None);
        Ok(submitted);
        Assert.True(submitted.Value.Posted, submitted.Value.NotPostedReason);
        Assert.Equal(77.50m, submitted.Value.Amount);
        _fixture.DbContext.ChangeTracker.Clear();

        var payerInvoice = _fixture.DbContext.SalesInvoices.Single(i => i.Id == submitted.Value.InvoiceId);
        Assert.Equal(_fixture.DbContext.InsurancePayers.Single().CustomerId, payerInvoice.CustomerId);

        var reason = _fixture.DbContext.ClinicalCatalogItems
            .Single(i => i.Code == "NOT-COVERED" && i.CatalogId == _fixture.DbContext.ClinicalCatalogs.Single(c => c.Code == InsuranceClaims.RejectionCatalog).Id);

        Ok(await new SettleClaimBatchCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, _sender)
            .Handle(new SettleClaimBatchCommand(created.Value, [new ClaimRejectionInput(dressing, 17.50m, reason.Id)]), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        var detail = (await new GetClaimBatchQueryHandler(_fixture.DbContext, _clock).Handle(new GetClaimBatchQuery(created.Value), CancellationToken.None)).Value;
        Assert.Equal("Settled", detail.Batch.Status);
        Assert.Equal(17.50m, detail.Batch.RejectedAmount);
        Assert.Equal(60m, detail.Batch.Balance);
        Assert.Equal("MOH-123456", detail.Lines[0].MemberNumber);
        Assert.Equal("Rejected", (await Billing()).Charges.Single(c => c.Id == dressing).ClaimStatus);

        Ok(await new RecordClaimPaymentCommandHandler(_fixture.DbContext, _clock, _sender)
            .Handle(new RecordClaimPaymentCommand(created.Value, 60m, _cashAccountId, "TRF-1"), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(SalesInvoiceStatus.Paid, _fixture.DbContext.SalesInvoices.Single(i => i.Id == submitted.Value.InvoiceId).Status);
    }

    [Fact]
    public async Task AClaimedCharge_KeepsItsPatientInvoice_UntilTakenOutOfTheClaim()
    {
        await EnrolInStandardPlan();
        var consultation = await Charge(_consultationId);
        var invoice = await Invoice(false, consultation);
        var payerId = _fixture.DbContext.InsurancePayers.Single().Id;

        var batch = await new CreateClaimBatchCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreateClaimBatchCommand(payerId, new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31)), CancellationToken.None);
        Ok(batch);
        _fixture.DbContext.ChangeTracker.Clear();

        var cancel = await new CancelSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CancelSalesInvoiceCommand(invoice.InvoiceId!.Value), CancellationToken.None);
        Assert.True(cancel.IsFailure);
        _fixture.DbContext.ChangeTracker.Clear();

        Ok(await new DeleteClaimBatchCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new DeleteClaimBatchCommand(batch.Value), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        Ok(await new CancelSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CancelSalesInvoiceCommand(invoice.InvoiceId!.Value), CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        var charge = Stored(consultation);
        Assert.Equal(PatientChargeStatus.Pending, charge.Status);
        Assert.Equal(0m, charge.InsurerShare);
        Assert.Null(charge.PatientInsuranceId);
    }

    [Fact]
    public async Task EditingAPlan_AddsAndDropsCoverageRows()
    {
        var planId = await Plan(await Payer(), 0, null, new CoverageInput(BillableServiceCategory.Consultation, 80m, false));
        _fixture.DbContext.ChangeTracker.Clear();

        Ok(await new UpdatePayerPlanCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new UpdatePayerPlanCommand(planId, "Standard", null, 15m, 5000m,
                [new CoverageInput(BillableServiceCategory.Laboratory, 70m, true), new CoverageInput(BillableServiceCategory.Imaging, 60m, true)]),
            CancellationToken.None));
        _fixture.DbContext.ChangeTracker.Clear();

        var plan = Assert.Single(Assert.Single((await new ListInsurancePayersQueryHandler(_fixture.DbContext)
            .Handle(new ListInsurancePayersQuery(), CancellationToken.None)).Value).Plans);
        Assert.Equal(["Laboratory", "Imaging"], plan.Coverage.Select(c => c.Category).OrderByDescending(c => c));
        Assert.Equal(15m, plan.VisitCopay);
        Assert.Equal(5000m, plan.AnnualCap);
    }
}
