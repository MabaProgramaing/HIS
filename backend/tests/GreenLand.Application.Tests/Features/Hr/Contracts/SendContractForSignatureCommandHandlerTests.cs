using GreenLand.Application.Features.Hr.Contracts.Commands.SendContractForSignature;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Contracts;

/// <summary>
/// P1 gap-analysis finding: no command existed for moving a contract out to signature at all before
/// this handler. Confirmed via grep to have had zero test coverage.
/// </summary>
public sealed class SendContractForSignatureCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private SendContractForSignatureCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    private EmploymentContract SeedContract(Action<EmploymentContract>? configure = null)
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-CTR1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "CTR-EMP", PersonName.Create("Test", "Contract"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var contract = EmploymentContract.Create(
            "CTR-SEND-1", employee.Id, position.Id, ContractType.Permanent, new DateOnly(2026, 1, 1), null, 3, 30, 5000m, null, null, null);

        // The contract reaches the table in the state the test wants. Inserting it and then
        // attaching a detached copy is the shape the child-insert guard refuses (HIS-104).
        configure?.Invoke(contract);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, contract);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return contract;
    }

    [Fact]
    public async Task Handle_DraftContract_MovesToPendingSignature()
    {
        var contract = SeedContract();

        var result = await CreateHandler().Handle(new SendContractForSignatureCommand(contract.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var reloaded = _fixture.DbContext.EmploymentContracts.Single(c => c.Id == contract.Id);
        Assert.Equal(ContractStatus.PendingSignature, reloaded.Status);
    }

    [Fact]
    public async Task Handle_AlreadyActiveContract_Fails()
    {
        var contract = SeedContract(c => c.Activate());

        var result = await CreateHandler().Handle(new SendContractForSignatureCommand(contract.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Contract.NotDraft", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentContract_Fails()
    {
        var result = await CreateHandler().Handle(new SendContractForSignatureCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Contract.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
