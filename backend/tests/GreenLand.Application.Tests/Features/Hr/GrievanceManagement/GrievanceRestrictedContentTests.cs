using GreenLand.Application.Features.Hr.GrievanceManagement.Queries.GetGrievanceById;
using GreenLand.Application.Features.Hr.GrievanceManagement.Queries.ListGrievanceInvestigationNotes;
using GreenLand.Application.Features.Hr.GrievanceManagement.Queries.ListGrievances;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.GrievanceManagement;

/// <summary>
/// First-ever Application-layer coverage for the Grievance read side. A gap-analysis re-audit found that
/// unlike its own sibling <c>DisciplinaryCase</c> (spec §204's case-notes permission tier), a
/// <see cref="Grievance"/>'s free-text fields and its <see cref="GrievanceInvestigationNote"/> children were
/// returned in full to anyone holding the blanket <c>hr:grievances:read</c>, with zero use of the entity's
/// own <see cref="ConfidentialityLevel"/> field and zero audit trail -- despite that field already existing
/// specifically to gate this (see <see cref="Grievance"/>'s own doc comment: "reuses the same enum
/// <c>EmployeeDocument</c> already carries"). These tests cover the fix across all three read paths.
/// </summary>
public sealed class GrievanceRestrictedContentTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeAuditService _auditService = new();

    private FakeCurrentUserService CallerWithRestrictedPermission() => new()
    {
        UserId = Guid.NewGuid(),
        GrantedPermissions = ["hr:grievances:read", "hr:grievances:restricted:read"]
    };

    private FakeCurrentUserService CallerWithoutRestrictedPermission() => new()
    {
        UserId = Guid.NewGuid(),
        GrantedPermissions = ["hr:grievances:read"]
    };

    private Guid SeedGrievance(ConfidentialityLevel level)
    {
        var grievance = Grievance.Create(
            null, isAnonymous: true, null, GrievanceCategory.Harassment, "A sensitive description", new DateOnly(2026, 1, 1), level);

        _fixture.DbContext.Grievances.Add(grievance);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return grievance.Id;
    }

    private void SeedInvestigationNote(Guid grievanceId, string note)
    {
        _fixture.DbContext.GrievanceInvestigationNotes.Add(GrievanceInvestigationNote.Create(grievanceId, note, "Investigator One", DateTimeOffset.UtcNow));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task GetById_RestrictedWithoutPermission_MasksSensitiveFieldsAndDoesNotAudit()
    {
        var id = SeedGrievance(ConfidentialityLevel.Restricted);
        var currentUser = CallerWithoutRestrictedPermission();
        var handler = new GetGrievanceByIdQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new GetGrievanceByIdQuery(id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("Redacted", result.Value.Description);
        Assert.Empty(_auditService.Events);
    }

    [Fact]
    public async Task GetById_RestrictedWithPermission_RevealsContentAndAudits()
    {
        var id = SeedGrievance(ConfidentialityLevel.Restricted);
        var currentUser = CallerWithRestrictedPermission();
        var handler = new GetGrievanceByIdQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new GetGrievanceByIdQuery(id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("A sensitive description", result.Value.Description);
        var auditEvent = Assert.Single(_auditService.Events);
        Assert.Equal("hr.grievance.restricted-content.viewed", auditEvent.EventType);
    }

    [Fact]
    public async Task GetById_NotRestricted_VisibleWithoutPermissionAndNeverAudited()
    {
        var id = SeedGrievance(ConfidentialityLevel.Internal);
        var currentUser = CallerWithoutRestrictedPermission();
        var handler = new GetGrievanceByIdQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new GetGrievanceByIdQuery(id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("A sensitive description", result.Value.Description);
        Assert.Empty(_auditService.Events);
    }

    [Fact]
    public async Task ListGrievances_MixedConfidentiality_MasksOnlyTheRestrictedOnes()
    {
        SeedGrievance(ConfidentialityLevel.Restricted);
        SeedGrievance(ConfidentialityLevel.Internal);
        var currentUser = CallerWithoutRestrictedPermission();
        var handler = new ListGrievancesQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new ListGrievancesQuery(null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.Single(result.Value.Items, x => x.Description.Contains("Redacted"));
        Assert.Single(result.Value.Items, x => x.Description == "A sensitive description");
        Assert.Empty(_auditService.Events);
    }

    [Fact]
    public async Task ListGrievances_RestrictedWithPermission_AuditsOnlyTheRestrictedIds()
    {
        var restrictedId = SeedGrievance(ConfidentialityLevel.Restricted);
        SeedGrievance(ConfidentialityLevel.Internal);
        var currentUser = CallerWithRestrictedPermission();
        var handler = new ListGrievancesQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new ListGrievancesQuery(null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.All(result.Value.Items, x => Assert.DoesNotContain("Redacted", x.Description));
        var auditEvent = Assert.Single(_auditService.Events);
        Assert.Contains(restrictedId.ToString(), auditEvent.Metadata);
    }

    [Fact]
    public async Task ListInvestigationNotes_RestrictedWithoutPermission_MasksEveryNote()
    {
        var id = SeedGrievance(ConfidentialityLevel.Restricted);
        SeedInvestigationNote(id, "Interviewed witness A -- confirmed the allegation.");
        var currentUser = CallerWithoutRestrictedPermission();
        var handler = new ListGrievanceInvestigationNotesQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new ListGrievanceInvestigationNotesQuery(id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var note = Assert.Single(result.Value);
        Assert.Contains("Redacted", note.Note);
        Assert.Empty(_auditService.Events);
    }

    [Fact]
    public async Task ListInvestigationNotes_RestrictedWithPermission_RevealsAndAudits()
    {
        var id = SeedGrievance(ConfidentialityLevel.Restricted);
        SeedInvestigationNote(id, "Interviewed witness A -- confirmed the allegation.");
        var currentUser = CallerWithRestrictedPermission();
        var handler = new ListGrievanceInvestigationNotesQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new ListGrievanceInvestigationNotesQuery(id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var note = Assert.Single(result.Value);
        Assert.Equal("Interviewed witness A -- confirmed the allegation.", note.Note);
        var auditEvent = Assert.Single(_auditService.Events);
        Assert.Equal("hr.grievance.restricted-content.viewed", auditEvent.EventType);
    }

    [Fact]
    public async Task ListInvestigationNotes_NotRestricted_VisibleWithoutPermission()
    {
        var id = SeedGrievance(ConfidentialityLevel.Public);
        SeedInvestigationNote(id, "Routine follow-up note.");
        var currentUser = CallerWithoutRestrictedPermission();
        var handler = new ListGrievanceInvestigationNotesQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new ListGrievanceInvestigationNotesQuery(id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Routine follow-up note.", Assert.Single(result.Value).Note);
        Assert.Empty(_auditService.Events);
    }

    public void Dispose() => _fixture.Dispose();
}
