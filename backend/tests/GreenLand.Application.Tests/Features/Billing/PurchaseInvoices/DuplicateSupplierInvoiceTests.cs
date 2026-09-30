using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PurchaseInvoices;

/// <summary>
/// Spec §102: the same supplier invoice keyed twice would be paid twice. Recognised by the number printed on the
/// supplier's own invoice, per supplier, however it is punctuated; a withdrawn (cancelled or voided) invoice does not count.
/// </summary>
public class DuplicateSupplierInvoiceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _periodId;
    private readonly Guid _payableId;
    private readonly Guid _expenseId;
    private readonly Guid _supplierId;
    private readonly Guid _otherSupplierId;

    public DuplicateSupplierInvoiceTests()
    {
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);
        var acme = Supplier.Create("SUP-1", "Acme Supplies", null, 30);
        var globex = Supplier.Create("SUP-2", "Globex", null, 30);

        _fixture.DbContext.FiscalYears.Add(year);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Accounts.AddRange(payable, expense);
        _fixture.DbContext.BillingSuppliers.AddRange(acme, globex);
        _fixture.DbContext.SaveChanges();

        _periodId = period.Id;
        _payableId = payable.Id;
        _expenseId = expense.Id;
        _supplierId = acme.Id;
        _otherSupplierId = globex.Id;
    }

    public void Dispose() => _fixture.Dispose();

    private CreatePurchaseInvoiceCommandHandler Handler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private async Task<GreenLand.Application.Common.Models.Result<Guid>> CreateAsync(string? supplierNumber, Guid? supplierId = null, decimal amount = 100m) =>
        await Handler().Handle(
            new CreatePurchaseInvoiceCommand(
                supplierId ?? _supplierId, _periodId, new DateOnly(2026, 1, 25), _payableId, _expenseId, null, null, [TestInvoices.PurchaseLine(amount)], supplierNumber),
            CancellationToken.None);

    // ------------------------------------------------------------------ the number itself

    [Theory]
    [InlineData("INV-0042", "INV0042")]
    [InlineData("inv 0042", "INV0042")]
    [InlineData("  Inv/0042 ", "INV0042")]
    [InlineData("INV.0042", "INV0042")]
    [InlineData("42", "42")]
    [InlineData("فاتورة-7", "فاتورة7")]
    public void TheKey_KeepsOnlyLettersAndDigits_UpperCased(string typed, string expected)
    {
        Assert.Equal(expected, PurchaseInvoice.NormalizeSupplierInvoiceNumber(typed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("---")]
    public void NothingToCompare_IsNoKey(string? typed)
    {
        Assert.Null(PurchaseInvoice.NormalizeSupplierInvoiceNumber(typed));
    }

    [Fact]
    public void AnInvoiceKeepsTheNumberAsTyped_AndItsKey()
    {
        var invoice = TestInvoices.Purchase(
            _ => "PINV-1", Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 25), Guid.NewGuid(), Guid.NewGuid(), 10m, null, "  inv-0042 ");

        Assert.Equal("inv-0042", invoice.SupplierInvoiceNumber);
        Assert.Equal("INV0042", invoice.SupplierInvoiceKey);
    }

    [Fact]
    public void ANumberWithNothingToCompare_IsRefused_ButNoNumberAtAllIsFine()
    {
        Assert.Throws<ArgumentException>(() => TestInvoices.Purchase(
            _ => "PINV-1", Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 25), Guid.NewGuid(), Guid.NewGuid(), 10m, null, "---"));

        var plain = TestInvoices.Purchase(
            _ => "PINV-1", Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 25), Guid.NewGuid(), Guid.NewGuid(), 10m);
        Assert.Null(plain.SupplierInvoiceNumber);
        Assert.Null(plain.SupplierInvoiceKey);
    }

    // ------------------------------------------------------------------ the handler

    [Fact]
    public async Task TheSameSupplierInvoice_CannotBeEnteredTwice_HoweverItIsPunctuated()
    {
        Assert.True((await CreateAsync("INV-0042")).IsSuccess);

        foreach (var again in new[] { "INV-0042", "inv 0042", "INV0042", " Inv/0042" })
        {
            var result = await CreateAsync(again);

            Assert.True(result.IsFailure, again);
            Assert.Equal("PurchaseInvoice.DuplicateSupplierInvoice", result.FirstError.Code);
            Assert.Equal(GreenLand.Application.Common.Models.ErrorType.Conflict, result.FirstError.Type);
        }

        Assert.Equal(1, await _fixture.DbContext.PurchaseInvoices.CountAsync());
    }

    [Fact]
    public async Task TheAnswerNamesTheInvoiceAlreadyRecorded()
    {
        var first = await CreateAsync("INV-0042");
        var existing = await _fixture.DbContext.PurchaseInvoices.AsNoTracking().SingleAsync(i => i.Id == first.Value);

        var result = await CreateAsync("INV-0042");

        Assert.Contains(existing.Number, result.FirstError.Message);
        Assert.Contains("SUP-1", result.FirstError.Message);
    }

    [Fact]
    public async Task ADifferentSupplier_MayUseTheSameNumber_AndADifferentNumberIsFine()
    {
        Assert.True((await CreateAsync("INV-0042")).IsSuccess);

        Assert.True((await CreateAsync("INV-0042", _otherSupplierId)).IsSuccess);
        Assert.True((await CreateAsync("INV-0043")).IsSuccess);
    }

    [Fact]
    public async Task InvoicesWithNoSupplierNumber_AreNeverTreatedAsDuplicates()
    {
        Assert.True((await CreateAsync(null)).IsSuccess);
        Assert.True((await CreateAsync(null)).IsSuccess);
        Assert.True((await CreateAsync("  ")).IsSuccess);
    }

    [Theory]
    [InlineData(PurchaseInvoiceStatus.Cancelled)]
    [InlineData(PurchaseInvoiceStatus.Voided)]
    public async Task AWithdrawnInvoice_DoesNotBlockItsCorrectedReplacement(PurchaseInvoiceStatus withdrawn)
    {
        var first = await CreateAsync("INV-0042");
        var invoice = await _fixture.DbContext.PurchaseInvoices.SingleAsync(i => i.Id == first.Value);

        if (withdrawn == PurchaseInvoiceStatus.Cancelled)
            invoice.Cancel();
        else
        {
            invoice.MarkPosted(Guid.NewGuid());
            invoice.MarkVoided(Guid.NewGuid());
        }

        await _fixture.DbContext.SaveChangesAsync();

        Assert.True((await CreateAsync("INV-0042")).IsSuccess);
    }

    [Fact]
    public async Task APostedOrPartPaidInvoice_StillBlocksAReEntry()
    {
        var first = await CreateAsync("INV-0042");
        var invoice = await _fixture.DbContext.PurchaseInvoices.SingleAsync(i => i.Id == first.Value);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyPayment(40m);
        await _fixture.DbContext.SaveChangesAsync();

        Assert.Equal("PurchaseInvoice.DuplicateSupplierInvoice", (await CreateAsync("INV-0042")).FirstError.Code);
    }

    [Fact]
    public void TheValidator_CapsTheLengthOfTheNumber()
    {
        var validator = new CreatePurchaseInvoiceCommandValidator();
        var ok = new CreatePurchaseInvoiceCommand(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 25), Guid.NewGuid(), Guid.NewGuid(), null, null, [TestInvoices.PurchaseLine(1m)], new string('A', 64));
        var tooLong = ok with { SupplierInvoiceNumber = new string('A', 65) };

        Assert.True(validator.Validate(ok).IsValid);
        Assert.False(validator.Validate(tooLong).IsValid);
    }

    /// <summary>Two people entering the same invoice at once both pass the handler's check; the index is what stops the second.</summary>
    [Fact]
    public async Task TheDatabase_RefusesADuplicateEvenWhenTheHandlerWasRaced()
    {
        Assert.True((await CreateAsync("INV-0042")).IsSuccess);

        var racer = TestInvoices.Purchase(
            _ => "PINV-RACE", _supplierId, _periodId, new DateOnly(2026, 1, 25), _payableId, _expenseId, 100m, null, "inv 0042");
        _fixture.DbContext.PurchaseInvoices.Add(racer);

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(() => _fixture.DbContext.SaveChangesAsync());
    }
}
