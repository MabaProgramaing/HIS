using GreenLand.Application.Features.Hr.Documents.Commands.DeleteEmployeeDocument;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.Documents;

/// <summary>First test coverage for this handler. Also proves the spec §52 legal-hold enforcement point: an
/// active <see cref="LegalHold"/> on the owning employee must block the delete, the one real destructive
/// operation this codebase has for employee records.</summary>
public sealed class DeleteEmployeeDocumentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _employeeId;
    private readonly Guid _documentId;

    public DeleteEmployeeDocumentCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();
        var employee = Employee.Create(
            "EMP1", PersonName.Create("Test", "Employee"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var document = EmployeeDocument.Create(
            employee.Id, DocumentType.Other, null, null, null, null, null, ConfidentialityLevel.Internal,
            "file.pdf", "application/pdf", 1024, "storage/file.pdf", new string('a', 64), null, null);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, document);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
        _documentId = document.Id;
    }

    private DeleteEmployeeDocumentCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ExistingDocumentNoHold_SoftDeletesIt()
    {
        var result = await CreateHandler().Handle(new DeleteEmployeeDocumentCommand(_documentId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var document = _fixture.DbContext.EmployeeDocuments.IgnoreQueryFilters().Single(d => d.Id == _documentId);
        Assert.True(document.IsDeleted);
    }

    [Fact]
    public async Task Handle_NonExistentDocument_Fails()
    {
        var result = await CreateHandler().Handle(new DeleteEmployeeDocumentCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Document.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_EmployeeUnderActiveLegalHold_RefusesDeleteAndLeavesDocumentIntact()
    {
        var hold = LegalHold.Create(_employeeId, "Pending litigation", null, Guid.NewGuid(), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        _fixture.DbContext.LegalHolds.Add(hold);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new DeleteEmployeeDocumentCommand(_documentId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Document.UnderLegalHold", result.FirstError.Code);

        var document = _fixture.DbContext.EmployeeDocuments.IgnoreQueryFilters().Single(d => d.Id == _documentId);
        Assert.False(document.IsDeleted);
    }

    [Fact]
    public async Task Handle_EmployeeWithLiftedHold_AllowsDelete()
    {
        var hold = LegalHold.Create(_employeeId, "Pending litigation", null, Guid.NewGuid(), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        hold.Lift(Guid.NewGuid(), new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero));
        _fixture.DbContext.LegalHolds.Add(hold);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new DeleteEmployeeDocumentCommand(_documentId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    public void Dispose() => _fixture.Dispose();
}
