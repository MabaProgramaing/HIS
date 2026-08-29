using System.Text;
using GreenLand.Application.Features.Hr.Documents.DTOs;
using GreenLand.Application.Features.Hr.Documents.Queries.DownloadEmployeeDocument;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.Documents;

/// <summary>
/// Covers the P0 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md)
/// that <see cref="ConfidentialityLevel"/> on employee documents was stored but never enforced as an access
/// gate -- a Restricted document was downloadable by anyone holding the blanket <c>hr:documents:read</c>
/// permission. Confirmed via grep to have had zero dedicated test coverage before this file.
/// </summary>
public sealed class DownloadEmployeeDocumentRestrictedAccessTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeFileStorageService _fileStorageService = new();
    private readonly FakeAuditService _auditService = new();
    private readonly Guid _employeeId;

    public DownloadEmployeeDocumentRestrictedAccessTests()
    {
        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Operations");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "Operations", OrgUnitType.Department);
        var job = Job.Create("J1", "Staff", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        var employee = Employee.Create(
            "EMP1", GreenLand.Domain.ValueObjects.PersonName.Create("Huda", "Rashid"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
    }

    private async Task<Guid> CreateDocumentAsync(ConfidentialityLevel confidentialityLevel)
    {
        var content = Encoding.UTF8.GetBytes("document contents");
        var saveResult = await _fileStorageService.SaveAsync(new MemoryStream(content), "file.pdf", "hr-documents");

        var document = EmployeeDocument.Create(
            _employeeId, DocumentType.NationalId, null, null, null, null, null,
            confidentialityLevel, "file.pdf", "application/pdf", content.Length, saveResult.StoragePath, saveResult.Sha256Hash, null, null);

        _fixture.DbContext.EmployeeDocuments.Add(document);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return document.Id;
    }

    private DownloadEmployeeDocumentQueryHandler CreateHandler(HashSet<string>? grantedPermissions = null) => new(
        _fixture.DbContext, _fileStorageService, new FakeCurrentUserService { GrantedPermissions = grantedPermissions }, _auditService);

    [Fact]
    public async Task Handle_RestrictedDocumentWithoutRestrictedPermission_IsDenied()
    {
        var documentId = await CreateDocumentAsync(ConfidentialityLevel.Restricted);

        var result = await CreateHandler(["hr:documents:read"]).Handle(new DownloadEmployeeDocumentQuery(documentId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Document.RestrictedAccessDenied", result.FirstError.Code);

        var auditEvent = Assert.Single(_auditService.Events);
        Assert.Equal("Failure", auditEvent.Result);
    }

    [Fact]
    public async Task Handle_RestrictedDocumentWithRestrictedPermission_Succeeds()
    {
        var documentId = await CreateDocumentAsync(ConfidentialityLevel.Restricted);

        var result = await CreateHandler(["hr:documents:read", EmployeeDocumentDto.RestrictedPermissionCode])
            .Handle(new DownloadEmployeeDocumentQuery(documentId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var auditEvent = Assert.Single(_auditService.Events);
        Assert.Equal("Success", auditEvent.Result);
    }

    [Theory]
    [InlineData(ConfidentialityLevel.Public)]
    [InlineData(ConfidentialityLevel.Internal)]
    [InlineData(ConfidentialityLevel.Confidential)]
    public async Task Handle_NonRestrictedDocumentWithoutRestrictedPermission_StillSucceeds(ConfidentialityLevel level)
    {
        var documentId = await CreateDocumentAsync(level);

        var result = await CreateHandler(["hr:documents:read"]).Handle(new DownloadEmployeeDocumentQuery(documentId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    public void Dispose() => _fixture.Dispose();
}
