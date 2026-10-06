using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Application.Features.Emr.ClinicalOrders.Commands.CancelClinicalOrder;
using GreenLand.Application.Features.Emr.ClinicalOrders.Commands.PlaceClinicalOrder;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Billing.PatientBilling;

/// <summary>Lab, imaging and procedure orders charge their priced service automatically, in the order's own save.</summary>
public class OrderChargeTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 10, 6, 7, 0, 0, TimeSpan.Zero);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Now);
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly Guid _patientId;
    private readonly Guid _visitId;
    private readonly Guid _cbcId;
    private readonly Guid _xrayId;
    private readonly Guid _unpricedLabId;

    public OrderChargeTests()
    {
        var db = _fixture.DbContext;
        ClinicalReferenceSeeder.SeedAsync(db).GetAwaiter().GetResult();

        var doctor = AppUser.Create("dr.ahmad", "hash", PersonName.Create("Ahmad", "Hassan"), ContactInfo.Create("a@example.com"));
        var patient = Patient.Create(PersonName.Create("Omar", "Khalil"), new DateOnly(1985, 1, 1), BiologicalSex.Male);
        var visit = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main", Now);
        var cbc = LabTestDefinition.Create("CBC-T", "Complete blood count");
        var unpriced = LabTestDefinition.Create("ESR-T", "Erythrocyte sedimentation rate");
        var xray = RadiologyStudyDefinition.Create("XR-KNEE-T", "Knee X-ray", "XR");

        db.AppUsers.Add(doctor);
        db.Patients.Add(patient);
        db.Encounters.Add(visit);
        db.LabTestDefinitions.AddRange(cbc, unpriced);
        db.RadiologyStudyDefinitions.Add(xray);
        db.SaveChanges();

        db.BillableServices.AddRange(
            BillableService.Create("LAB-CBC", "Complete blood count", "صورة دم كاملة", BillableServiceCategory.Laboratory, 45m,
                orderable: new BillableOrderable(BillableOrderableKind.LabTest, cbc.Id)),
            BillableService.Create("IMG-KNEE", "Knee X-ray", "صورة أشعة للركبة", BillableServiceCategory.Imaging, 80m,
                orderable: new BillableOrderable(BillableOrderableKind.ImagingStudy, xray.Id)));
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _currentUser.UserId = doctor.Id;
        _patientId = patient.Id;
        _visitId = visit.Id;
        _cbcId = cbc.Id;
        _xrayId = xray.Id;
        _unpricedLabId = unpriced.Id;
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task<Guid> Order(OrderType type, Guid? lab = null, Guid? study = null)
    {
        var result = await new PlaceClinicalOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock).Handle(
            new PlaceClinicalOrderCommand(_patientId, _visitId, type, OrderPriority.Routine, "Knee pain", null, null, null, lab, study),
            CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private List<PatientCharge> Charges() => [.. _fixture.DbContext.PatientCharges];

    [Fact]
    public async Task OrderingAPricedLabTestOrStudy_ChargesIt_AgainstTheVisitAndTheOrder()
    {
        var labOrder = await Order(OrderType.Laboratory, lab: _cbcId);
        var imagingOrder = await Order(OrderType.Imaging, study: _xrayId);

        var charges = Charges();
        Assert.Equal(2, charges.Count);

        var lab = charges.Single(c => c.ClinicalOrderId == labOrder);
        Assert.Equal(45m, lab.Amount);
        Assert.Equal(BillableServiceCategory.Laboratory, lab.Category);
        Assert.Equal(_visitId, lab.EncounterId);
        Assert.Equal(VisitCharges.OrderKey(labOrder), lab.SourceKey);

        Assert.Equal(80m, charges.Single(c => c.ClinicalOrderId == imagingOrder).Amount);
    }

    [Fact]
    public async Task AnUnpricedTest_ChargesNothing()
    {
        await Order(OrderType.Laboratory, lab: _unpricedLabId);
        Assert.Empty(Charges());
    }

    [Fact]
    public async Task CancellingTheOrder_VoidsItsPendingCharge_AsNotPerformed()
    {
        var orderId = await Order(OrderType.Laboratory, lab: _cbcId);

        var cancelled = await new CancelClinicalOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new CancelClinicalOrderCommand(orderId, "Ordered on the wrong patient"), CancellationToken.None);
        Assert.True(cancelled.IsSuccess, cancelled.IsFailure ? cancelled.FirstError.Message : null);

        var charge = Assert.Single(Charges());
        Assert.Equal(PatientChargeStatus.Voided, charge.Status);
        Assert.Equal("Service not performed", charge.VoidReason);
    }

    [Fact]
    public async Task AnInvoicedCharge_IsLeftForBillingToCredit_WhenTheOrderIsCancelled()
    {
        var orderId = await Order(OrderType.Laboratory, lab: _cbcId);
        var db = _fixture.DbContext;
        var customer = Customer.ForPatient(_patientId, "000001", "Omar Khalil", null);
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "October", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));
        var receivable = Account.Create("1200", "Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Revenue", AccountType.Revenue, isPostingAccount: true);
        db.Customers.Add(customer);
        db.FiscalYears.Add(year);
        db.FiscalPeriods.Add(period);
        db.Accounts.AddRange(receivable, revenue);
        var invoice = TestInvoices.Sales(_ => "SI-TEST-1", customer.Id, period.Id, new DateOnly(2026, 10, 6), receivable.Id, revenue.Id, 45m);
        db.SalesInvoices.Add(invoice);
        db.PatientCharges.Single().MarkInvoiced(invoice.Id);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        await new CancelClinicalOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new CancelClinicalOrderCommand(orderId, "Not needed"), CancellationToken.None);

        Assert.Equal(PatientChargeStatus.Invoiced, Assert.Single(Charges()).Status);
    }

    [Fact]
    public async Task AService_IsChargedAsTheKindOfOrderItIsFor_AndOnlyOncePerTest()
    {
        var wrongCategory = await new CreateBillableServiceCommandValidator().ValidateAsync(
            new CreateBillableServiceCommand("LAB-X", "Mislabelled", null, BillableServiceCategory.Imaging, 10m,
                OrderableKind: BillableOrderableKind.LabTest, OrderableDefinitionId: _cbcId));
        Assert.False(wrongCategory.IsValid);

        var duplicate = await new CreateBillableServiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateBillableServiceCommand("LAB-CBC-2", "Second CBC price", null, BillableServiceCategory.Laboratory, 50m,
                OrderableKind: BillableOrderableKind.LabTest, OrderableDefinitionId: _cbcId),
            CancellationToken.None);
        Assert.Equal("BillableService.Duplicate", duplicate.FirstError.Code);
    }
}
