using GreenLand.Application.Features.Hr.Requisitions.Commands.CreateRequisition;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Requisitions;

/// <summary>
/// Spec §129 "Numbering Sequences" -- <see cref="CreateRequisitionCommand.RequisitionNumber"/> is optional,
/// resolved the same facility-specific-then-company-wide-then-fail way as
/// <see cref="Application.Features.Hr.Employees.Commands.HireEmployee.HireEmployeeCommand.EmployeeNumber"/>.
/// </summary>
public sealed class CreateRequisitionCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _vacantPositionId;
    private readonly Guid _hiringManagerId;

    public CreateRequisitionCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);

        var vacantPosition = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        var managerPosition = Position.Create("POS2", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        managerPosition.MarkFilled();

        var hiringManager = Employee.Create(
            "MGR1", PersonName.Create("Huda", "Rashid"), Gender.Female, new DateOnly(1985, 1, 1),
            new DateOnly(2018, 1, 1), EmployeeType.FullTime, managerPosition.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, vacantPosition, managerPosition, hiringManager);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _vacantPositionId = vacantPosition.Id;
        _hiringManagerId = hiringManager.Id;
    }

    private CreateRequisitionCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private CreateRequisitionCommand BuildCommand(string? requisitionNumber) => new(
        requisitionNumber, _vacantPositionId, RequisitionType.NewPosition, null, 1, "Backfill headcount",
        null, null, null, _hiringManagerId, null, RequisitionPriority.Normal, null, RecruitmentChannel.Internal);

    [Fact]
    public async Task Handle_NoRequisitionNumberAndNoSequenceConfigured_FailsCleanly()
    {
        var result = await CreateHandler().Handle(BuildCommand(null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Requisition.NoNumberingSequence", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NoRequisitionNumberWithFacilitySequence_Generates()
    {
        _fixture.DbContext.NumberingSequences.Add(NumberingSequence.Create(_facilityId, NumberingSequenceType.RequisitionNumber, "REQ-", 4));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(BuildCommand(null), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var requisition = await _fixture.UnitOfWork.Repository<RecruitmentRequisition>().GetByIdAsync(result.Value, CancellationToken.None);
        Assert.Equal("REQ-0001", requisition!.RequisitionNumber);
    }

    [Fact]
    public async Task Handle_ExplicitRequisitionNumberSupplied_UsedAsIs()
    {
        _fixture.DbContext.NumberingSequences.Add(NumberingSequence.Create(_facilityId, NumberingSequenceType.RequisitionNumber, "REQ-", 4));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(BuildCommand("MANUAL-REQ-1"), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var requisition = await _fixture.UnitOfWork.Repository<RecruitmentRequisition>().GetByIdAsync(result.Value, CancellationToken.None);
        Assert.Equal("MANUAL-REQ-1", requisition!.RequisitionNumber);
    }

    public void Dispose() => _fixture.Dispose();
}
