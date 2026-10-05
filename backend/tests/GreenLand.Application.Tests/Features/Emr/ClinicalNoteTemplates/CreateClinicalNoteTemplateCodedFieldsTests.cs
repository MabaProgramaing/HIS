using GreenLand.Application.Features.Emr.ClinicalNoteTemplates.Commands.CreateClinicalNoteTemplate;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalNoteTemplates;

/// <summary>
/// A note template's specialty and department are picked from the "specialty" and "department"
/// catalogs (structured-data policy §1), with the text columns kept as a readable snapshot.
/// </summary>
public class CreateClinicalNoteTemplateCodedFieldsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly ClinicalCatalogItem _cardiology;
    private readonly ClinicalCatalogItem _emergencyDepartment;

    public CreateClinicalNoteTemplateCodedFieldsTests()
    {
        var specialties = ClinicalCatalog.Create("specialty", "Specialties", null, null, isSystem: true);
        var departments = ClinicalCatalog.Create("department", "Departments", null, null, isSystem: true);
        _cardiology = ClinicalCatalogItem.Create(specialties.Id, "CARD", "Cardiology", null);
        _emergencyDepartment = ClinicalCatalogItem.Create(departments.Id, "ED", "Emergency Department", null);

        _fixture.DbContext.ClinicalCatalogs.AddRange(specialties, departments);
        _fixture.DbContext.ClinicalCatalogItems.AddRange(_cardiology, _emergencyDepartment);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateClinicalNoteTemplateCommandHandler Handler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task CodedSpecialtyAndDepartment_AreStored_WithTheirNames()
    {
        var result = await Handler().Handle(
            new CreateClinicalNoteTemplateCommand("Cardiology SOAP", ClinicalNoteType.ProgressNote, false, null, null,
                SpecialtyItemId: _cardiology.Id, DepartmentItemId: _emergencyDepartment.Id),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        var stored = _fixture.DbContext.ClinicalNoteTemplates.Single(t => t.Id == result.Value);
        Assert.Equal(_cardiology.Id, stored.SpecialtyItemId);
        Assert.Equal("Cardiology", stored.Specialty);
        Assert.Equal(_emergencyDepartment.Id, stored.DepartmentItemId);
        Assert.Equal("Emergency Department", stored.Department);
    }

    [Fact]
    public async Task ADepartmentOfferedAsTheSpecialty_IsRefused()
    {
        var result = await Handler().Handle(
            new CreateClinicalNoteTemplateCommand("Mixed up", ClinicalNoteType.ProgressNote, false, null, null,
                SpecialtyItemId: _emergencyDepartment.Id),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Empty(_fixture.DbContext.ClinicalNoteTemplates.ToList());
    }

    public void Dispose() => _fixture.Dispose();
}
