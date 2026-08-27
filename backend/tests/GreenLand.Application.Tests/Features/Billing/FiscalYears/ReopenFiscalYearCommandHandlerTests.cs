using GreenLand.Application.Features.Billing.FiscalYears.Commands.ReopenFiscalYear;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.FiscalYears;

public class ReopenFiscalYearCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeAuditService _auditService = new();
    private readonly FakeCurrentUserService _currentUser = new();

    private ReopenFiscalYearCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _currentUser, _auditService);

    [Fact]
    public async Task Handle_ClosedYear_ReopensAndRecordsAuditEvent()
    {
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        fiscalYear.Close();
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ReopenFiscalYearCommand(fiscalYear.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var reopened = await _fixture.DbContext.FiscalYears.FirstAsync(y => y.Id == fiscalYear.Id);
        Assert.Equal(FiscalYearStatus.Open, reopened.Status);

        var auditEvent = Assert.Single(_auditService.Events);
        Assert.Contains(fiscalYear.Id.ToString(), auditEvent.Metadata);
    }

    [Fact]
    public async Task Handle_OpenYear_FailsInvalidTransition()
    {
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ReopenFiscalYearCommand(fiscalYear.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FiscalYear.InvalidTransition", result.FirstError.Code);
        Assert.Empty(_auditService.Events);
    }

    public void Dispose() => _fixture.Dispose();
}
