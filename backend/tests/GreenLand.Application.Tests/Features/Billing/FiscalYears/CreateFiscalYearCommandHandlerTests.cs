using GreenLand.Application.Features.Billing.FiscalYears.Commands.CreateFiscalYear;
using GreenLand.Application.Tests.TestDoubles;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.FiscalYears;

public class CreateFiscalYearCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateFiscalYearCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidYear_CreatesOpenFiscalYear()
    {
        var command = new CreateFiscalYearCommand("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var fiscalYear = await _fixture.DbContext.FiscalYears.FirstAsync(y => y.Id == result.Value);
        Assert.Equal("FY2026", fiscalYear.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        await CreateHandler().Handle(new CreateFiscalYearCommand("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new CreateFiscalYearCommand("fy2026", "Duplicate", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FiscalYear.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
