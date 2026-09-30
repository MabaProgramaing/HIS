using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollAccounting.Commands.CreatePayrollAccountMapping;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr;

/// <summary>
/// A payroll account mapping has to name a real, active, postable account (HIS-231).
///
/// <para>
/// <b>What was wrong.</b> The handler resolved the payroll component and the cost centre and refused either
/// if missing — and accepted <c>AccountCode</c>, the field the mapping exists for, as any non-empty string.
/// The entity's own summary said <i>"no Chart of Accounts entity exists anywhere in this build to
/// foreign-key against"</i>, which stopped being true when <c>Billing.Account</c> shipped. A comment that
/// was once accurate became the reason a check was never written.
/// </para>
///
/// <para>
/// <b>Why it mattered more than tidiness.</b> <c>GeneratePayrollJournalEntryCommandHandler</c> resolves
/// components through this mapping, builds a balanced double-entry journal and takes a SHA-256 checksum over
/// the sorted lines. A wrong code was accepted silently, <b>checksummed as if correct</b>, and surfaced only
/// when a human keyed the export into a real GL. The integrity hash certified the wrong thing faithfully.
/// </para>
///
/// <para>
/// <b>The three refusals are separate on purpose.</b> A typo, a retired account and a header account are
/// three different corrections for whoever is keying a chart of accounts, and a single
/// <i>"must be an active posting account"</i> makes them guess which.
/// </para>
/// </summary>
public class PayrollAccountMappingAccountGuardTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task AnAccountCodeThatDoesNotExist_IsRefused()
    {
        // The typo case, and the one that used to reach a payroll journal and be checksummed.
        await SeedAccountsAsync();

        var result = await HandleAsync("9999");

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollAccountMapping.AccountNotFound", result.FirstError.Code);
        Assert.Contains("9999", result.FirstError.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnInactiveAccount_IsRefused()
    {
        // A retired account is a real code, so a "does it exist" check alone would let it through -- and a
        // payroll journal naming a closed account is rejected by whoever receives it, not by us.
        await SeedAccountsAsync();

        var result = await HandleAsync("5199");

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollAccountMapping.AccountInactive", result.FirstError.Code);
    }

    [Fact]
    public async Task AHeaderAccount_IsRefused_InTheLedgersOwnWords()
    {
        // The case the GL already refuses at posting time. The wording is reused verbatim from
        // CreateSystemJournalEntryCommandHandler so the two surfaces do not describe one rule two ways.
        await SeedAccountsAsync();

        var result = await HandleAsync("5000");

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollAccountMapping.NotPostingAccount", result.FirstError.Code);
        Assert.Contains("is a header account and cannot receive postings", result.FirstError.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AValidPostingAccount_IsStillAccepted()
    {
        // The control. A guard that refuses everything passes the three tests above and is useless.
        await SeedAccountsAsync();

        var result = await HandleAsync("5100");

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var mapping = await _fixture.DbContext.PayrollAccountMappings.AsNoTracking().SingleAsync();
        Assert.Equal("5100", mapping.AccountCode);
    }

    [Fact]
    public async Task TheAccountNameComesFromTheChart_NotFromTheRequest()
    {
        // Two sources for one fact drift. The request still carries AccountName -- the API shape is
        // unchanged -- but a mapping created with a mistyped or outdated label would keep it for ever,
        // and the label is only ever read by a human reading the export.
        await SeedAccountsAsync();

        var result = await HandleAsync("5100", accountName: "Whatever the caller felt like typing");

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var mapping = await _fixture.DbContext.PayrollAccountMappings.AsNoTracking().SingleAsync();
        Assert.Equal("Basic salary expense", mapping.AccountName);
    }

    [Fact]
    public async Task ACodeWithSurroundingSpace_FindsTheAccount()
    {
        // PayrollAccountMapping.Create trims before storing, so a lookup that did not trim would report
        // a code missing that the same call would then have saved successfully.
        await SeedAccountsAsync();

        var result = await HandleAsync("  5100  ");

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        Assert.Equal("5100", (await _fixture.DbContext.PayrollAccountMappings.AsNoTracking().SingleAsync()).AccountCode);
    }

    // ---- fixture -----------------------------------------------------------------------------------

    private async Task SeedAccountsAsync()
    {
        _fixture.DbContext.Accounts.AddRange(
            Account.Create("5000", "Payroll expenses", AccountType.Expense, isPostingAccount: false),
            Account.Create("5100", "Basic salary expense", AccountType.Expense, isPostingAccount: true),
            Retired());

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private static Account Retired()
    {
        var account = Account.Create("5199", "Closed allowance account", AccountType.Expense, isPostingAccount: true);
        account.Deactivate();
        return account;
    }

    private Task<Result<Guid>> HandleAsync(string accountCode, string accountName = "Basic salary expense") =>
        new CreatePayrollAccountMappingCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(
                new CreatePayrollAccountMappingCommand(
                    PayrollComponentType.Earning, null, null, accountCode, accountName),
                CancellationToken.None);

    public void Dispose() => _fixture.Dispose();
}
