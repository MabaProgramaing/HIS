using GreenLand.Application.Features.Billing.FiscalPeriods.Commands.CloseFiscalPeriod;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.FiscalPeriods;

public class CloseFiscalPeriodCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CloseFiscalPeriodCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    [Fact]
    public async Task Handle_OpenPeriod_ClosesAndBlocksPostings()
    {
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CloseFiscalPeriodCommand(fiscalPeriod.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var closed = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == fiscalPeriod.Id);
        Assert.Equal(FiscalPeriodStatus.Closed, closed.Status);
        Assert.False(closed.CanAcceptPostings);
    }

    [Fact]
    public async Task Handle_AlreadyClosedPeriod_FailsInvalidTransition()
    {
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        fiscalPeriod.Close();
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CloseFiscalPeriodCommand(fiscalPeriod.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FiscalPeriod.InvalidTransition", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
