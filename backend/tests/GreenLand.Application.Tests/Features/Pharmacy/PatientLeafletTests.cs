using GreenLand.Application.Features.Pharmacy.Pickup;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Governed patient leaflets (spec §31; HIS-119).
///
/// <para>
/// These are <b>not</b> the instruction sheet §13 renders from the structured order — that one is
/// generated afresh every time and has no version to record. A leaflet is a document the hospital
/// wrote and approved, and the question these tests exist to answer is "which leaflet did this
/// patient actually get", asked months later.
/// </para>
///
/// <para>
/// The other half is the one the goal names outright: <b>a missing leaflet is visible, not silent.</b>
/// The selection never returns "nothing" without saying which kind of nothing it is, because the three
/// kinds have three different remedies.
/// </para>
/// </summary>
public class PatientLeafletTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private SavePatientLeafletCommandHandler SaveLeaflet() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private SavePatientLeafletVersionCommandHandler SaveVersion() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private PatientLeafletVersionLifecycleHandler Lifecycle() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private SelectPatientLeafletQueryHandler Select() => new(_fixture.DbContext);

    private PatientLeafletsQueryHandler List() => new(_fixture.DbContext);

    // ---- What a leaflet is about ----------------------------------------------------------------

    [Fact]
    public void ALeaflet_IsAboutAMedicationOrAClass_NeverNeitherAndNeverBoth()
    {
        var conceptId = Guid.NewGuid();
        var classId = Guid.NewGuid();

        // Neither: nothing could ever select it.
        Assert.Throws<ArgumentException>(() =>
            PatientLeaflet.Create(CounselingLanguage.English, "Anticoagulants"));

        // Both: that is two leaflets pretending to be one.
        Assert.Throws<ArgumentException>(() =>
            PatientLeaflet.Create(CounselingLanguage.English, "Warfarin", conceptId, classId));

        Assert.Equal(2, PatientLeaflet.Create(CounselingLanguage.English, "Warfarin", conceptId).Specificity);
        Assert.Equal(1, PatientLeaflet.Create(CounselingLanguage.English, "Anticoagulants", null, classId).Specificity);
    }

    [Fact]
    public void ALeaflet_CannotBeWrittenInInterpreted()
    {
        // CounselingLanguage.Interpreted describes how a conversation happened, not a language a
        // document can be written in. Allowing it would create leaflets nobody can read.
        var ex = Assert.Throws<ArgumentException>(() =>
            PatientLeaflet.Create(CounselingLanguage.Interpreted, "Warfarin", Guid.NewGuid()));

        Assert.Contains("interpreter", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    // ---- The version is what gets handed over ---------------------------------------------------

    [Fact]
    public void AVersionWithNoDocument_CannotBePublished()
    {
        var version = PatientLeafletVersion.CreateDraft(Guid.NewGuid(), 1);

        // A title and a promise. Publishing it would let a pharmacist "hand over" nothing and have
        // the record say they handed something over.
        var ex = Assert.Throws<InvalidOperationException>(() => version.Publish(Guid.NewGuid(), _clock.UtcNow));
        Assert.Contains("document", ex.Message, StringComparison.OrdinalIgnoreCase);

        version.AttachDocument(Guid.NewGuid());
        version.Publish(Guid.NewGuid(), _clock.UtcNow);

        Assert.Equal(FormulaVersionStatus.Published, version.Status);
        Assert.True(version.IsHandOverable);

        // And once published it is frozen — a revision is a new version, so last month's record
        // still resolves to the words that were actually handed over.
        Assert.Throws<InvalidOperationException>(() => version.UpdateDraft("a tweak"));
        Assert.Throws<InvalidOperationException>(() => version.AttachDocument(Guid.NewGuid()));
    }

    [Fact]
    public async Task VersionsNumberThemselves_AndOnlyTheirDocumentClassificationIsAccepted()
    {
        var world = await BuildWorldAsync();

        var leaflet = await NewLeafletAsync(CounselingLanguage.English, "Warfarin", world.ConceptId);

        var first = await SaveVersion().Handle(
            new SavePatientLeafletVersionCommand(leaflet, null, Summary: "First issue"), CancellationToken.None);
        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);

        var second = await SaveVersion().Handle(
            new SavePatientLeafletVersionCommand(leaflet, null), CancellationToken.None);
        Assert.True(second.IsSuccess, second.IsFailure ? second.FirstError.Message : null);

        var numbers = await _fixture.DbContext.PatientLeafletVersions.AsNoTracking()
            .Where(v => v.PatientLeafletId == leaflet)
            .Select(v => v.Version)
            .ToListAsync();

        Assert.Equal([1, 2], numbers.Order().ToList());

        // A document from a different classification would be visible to the wrong people: the
        // classification is what HIS-092 uses to decide who may read an attachment.
        var wrong = await AttachmentAsync(world, PharmacyAttachmentClassification.ControlledEvidence);

        var refused = await SaveVersion().Handle(
            new SavePatientLeafletVersionCommand(leaflet, first.Value, wrong), CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("PatientLeafletVersion.WrongClassification", refused.FirstError.Code);
    }

    [Fact]
    public async Task TwoLeafletsCannotCoverTheSameSubjectInTheSameLanguage()
    {
        var world = await BuildWorldAsync();

        await NewLeafletAsync(CounselingLanguage.English, "Warfarin", world.ConceptId);

        var duplicate = await SaveLeaflet().Handle(
            new SavePatientLeafletCommand(null, CounselingLanguage.English, "Warfarin (revised)", world.ConceptId),
            CancellationToken.None);

        Assert.True(duplicate.IsFailure);
        Assert.Equal("PatientLeaflet.Duplicate", duplicate.FirstError.Code);

        // The same subject in another language is a different leaflet, not a duplicate.
        var arabic = await SaveLeaflet().Handle(
            new SavePatientLeafletCommand(null, CounselingLanguage.Arabic, "الوارفارين", world.ConceptId),
            CancellationToken.None);

        Assert.True(arabic.IsSuccess, arabic.IsFailure ? arabic.FirstError.Message : null);
    }

    // ---- Selection: the missing leaflet is the interesting case ----------------------------------

    [Fact]
    public async Task WithNoLeafletAnywhere_TheAnswerSaysSo_RatherThanComingBackEmpty()
    {
        var world = await BuildWorldAsync();

        var result = await Select().Handle(
            new SelectPatientLeafletQuery(world.ConceptId, CounselingLanguage.English), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(LeafletSelectionOutcome.NoLeafletAtAll, result.Value.Outcome);
        Assert.False(result.Value.HasLeaflet);
        Assert.Contains("No patient leaflet has been written", result.Value.Message);
    }

    [Fact]
    public async Task TheThreeKindsOfMissing_AreToldApart()
    {
        var world = await BuildWorldAsync();

        // 2. A leaflet exists, in the wrong language. The remedy is a translation.
        var english = await NewLeafletAsync(CounselingLanguage.English, "Warfarin", world.ConceptId);

        var wrongLanguage = await Select().Handle(
            new SelectPatientLeafletQuery(world.ConceptId, CounselingLanguage.Arabic), CancellationToken.None);

        Assert.Equal(LeafletSelectionOutcome.NoLeafletInThatLanguage, wrongLanguage.Value.Outcome);
        Assert.Contains("English", wrongLanguage.Value.Message);

        // 3. A leaflet in the right language whose only version is a draft. The remedy is to publish
        // it, and saying "no leaflet" here would send somebody off to write one that already exists.
        await SaveVersion().Handle(new SavePatientLeafletVersionCommand(english, null), CancellationToken.None);

        var unpublished = await Select().Handle(
            new SelectPatientLeafletQuery(world.ConceptId, CounselingLanguage.English), CancellationToken.None);

        Assert.Equal(LeafletSelectionOutcome.NoPublishedVersion, unpublished.Value.Outcome);
    }

    [Fact]
    public async Task AnInterpretedConversation_HasNoWrittenLanguageToSelectFor()
    {
        var world = await BuildWorldAsync();
        await PublishedLeafletAsync(world, CounselingLanguage.English, "Warfarin", world.ConceptId);

        var result = await Select().Handle(
            new SelectPatientLeafletQuery(world.ConceptId, CounselingLanguage.Interpreted), CancellationToken.None);

        // Handing over the English leaflet because the interpreter spoke English would give the
        // patient a document they cannot read, and the record would claim otherwise.
        Assert.Equal(LeafletSelectionOutcome.NoLeafletInThatLanguage, result.Value.Outcome);
        Assert.Contains("interpreted", result.Value.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TheMedicationsOwnLeaflet_BeatsItsClasss_AndTheNewestPublishedVersionWins()
    {
        var world = await BuildWorldAsync();

        var classLeaflet = await PublishedLeafletAsync(
            world, CounselingLanguage.English, "Anticoagulants", null, world.TherapeuticClassId);

        // With only the class leaflet, that is what is handed over — a general leaflet beats none.
        var fallback = await Select().Handle(
            new SelectPatientLeafletQuery(world.ConceptId, CounselingLanguage.English), CancellationToken.None);

        Assert.Equal(classLeaflet.LeafletId, fallback.Value.PatientLeafletId);
        Assert.True(fallback.Value.IsClassLeaflet);

        var specific = await PublishedLeafletAsync(world, CounselingLanguage.English, "Warfarin", world.ConceptId);

        var chosen = await Select().Handle(
            new SelectPatientLeafletQuery(world.ConceptId, CounselingLanguage.English), CancellationToken.None);

        Assert.Equal(LeafletSelectionOutcome.Selected, chosen.Value.Outcome);
        Assert.Equal(specific.LeafletId, chosen.Value.PatientLeafletId);
        Assert.False(chosen.Value.IsClassLeaflet);
        Assert.Equal(1, chosen.Value.Version);

        // A second published version supersedes the first without rewriting it.
        var next = await SaveVersion().Handle(
            new SavePatientLeafletVersionCommand(specific.LeafletId, null), CancellationToken.None);

        await SaveVersion().Handle(
            new SavePatientLeafletVersionCommand(
                specific.LeafletId, next.Value, await AttachmentAsync(world, PharmacyAttachmentClassification.CounselingMaterial)),
            CancellationToken.None);

        await Lifecycle().Handle(new PublishPatientLeafletVersionCommand(next.Value), CancellationToken.None);

        var current = await Select().Handle(
            new SelectPatientLeafletQuery(world.ConceptId, CounselingLanguage.English), CancellationToken.None);

        Assert.Equal(2, current.Value.Version);
        Assert.Equal(next.Value, current.Value.PatientLeafletVersionId);
    }

    [Fact]
    public async Task ARetiredVersion_IsNotHandedOverAgain_ButIsStillThere()
    {
        var world = await BuildWorldAsync();
        var published = await PublishedLeafletAsync(world, CounselingLanguage.English, "Warfarin", world.ConceptId);

        var retired = await Lifecycle().Handle(
            new RetirePatientLeafletVersionCommand(published.VersionId), CancellationToken.None);

        Assert.True(retired.IsSuccess, retired.IsFailure ? retired.FirstError.Message : null);

        var result = await Select().Handle(
            new SelectPatientLeafletQuery(world.ConceptId, CounselingLanguage.English), CancellationToken.None);

        Assert.Equal(LeafletSelectionOutcome.NoPublishedVersion, result.Value.Outcome);

        // Never deleted: a patient was handed this, and that record has to keep resolving.
        var row = await _fixture.DbContext.PatientLeafletVersions.AsNoTracking()
            .SingleAsync(v => v.Id == published.VersionId);

        Assert.Equal(FormulaVersionStatus.Retired, row.Status);
        Assert.NotNull(row.RetiredAt);
    }

    [Fact]
    public async Task TheLibraryListing_ShowsEveryVersionAndWhoPublishedIt()
    {
        var world = await BuildWorldAsync();
        var published = await PublishedLeafletAsync(world, CounselingLanguage.English, "Warfarin", world.ConceptId);

        var result = await List().Handle(new PatientLeafletsQuery(world.ConceptId), CancellationToken.None);

        var leaflet = Assert.Single(result.Value);
        Assert.Equal("Warfarin", leaflet.Title);
        Assert.Equal("Amoxicillin 500 mg", leaflet.MedicationName);

        var version = Assert.Single(leaflet.Versions);
        Assert.Equal(FormulaVersionStatus.Published, version.Status);
        Assert.Equal(world.PharmacistId, version.PublishedByUserId);
        Assert.Equal("leaflet.pdf", version.AttachmentFileName);
        Assert.Equal(published.VersionId, version.Id);
    }

    // ---- The world ------------------------------------------------------------------------------

    private sealed record World(Guid ConceptId, Guid TherapeuticClassId, Guid PharmacistId);

    private sealed record Published(Guid LeafletId, Guid VersionId);

    private async Task<World> BuildWorldAsync()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        _fixture.DbContext.AppUsers.Add(pharmacist);
        _currentUser.UserId = pharmacist.Id;

        // "therapeutic-class" is not part of the shared pharmacy seed, so creating it here cannot
        // collide with it. ClinicalCatalogs.Code is unique and a second one fails the whole class.
        var classes = ClinicalCatalog.Create("therapeutic-class", "Therapeutic Classes", null, null, isSystem: true);
        _fixture.DbContext.ClinicalCatalogs.Add(classes);
        await _fixture.DbContext.SaveChangesAsync();

        var anticoagulants = ClinicalCatalogItem.Create(classes.Id, "ANTICOAG", "Anticoagulants");
        _fixture.DbContext.ClinicalCatalogItems.Add(anticoagulants);
        await _fixture.DbContext.SaveChangesAsync();

        var concept = MedicationConcept.Create(
            "AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId,
            therapeuticClassItemId: anticoagulants.Id);

        _fixture.DbContext.MedicationConcepts.Add(concept);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(concept.Id, anticoagulants.Id, pharmacist.Id);
    }

    private async Task<Guid> NewLeafletAsync(
        CounselingLanguage language, string title, Guid? conceptId = null, Guid? classId = null)
    {
        var result = await SaveLeaflet().Handle(
            new SavePatientLeafletCommand(null, language, title, conceptId, classId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task<Published> PublishedLeafletAsync(
        World world, CounselingLanguage language, string title, Guid? conceptId = null, Guid? classId = null)
    {
        var leafletId = await NewLeafletAsync(language, title, conceptId, classId);

        var draft = await SaveVersion().Handle(
            new SavePatientLeafletVersionCommand(
                leafletId, null, await AttachmentAsync(world, PharmacyAttachmentClassification.CounselingMaterial)),
            CancellationToken.None);

        Assert.True(draft.IsSuccess, draft.IsFailure ? draft.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var published = await Lifecycle().Handle(
            new PublishPatientLeafletVersionCommand(draft.Value), CancellationToken.None);

        Assert.True(published.IsSuccess, published.IsFailure ? published.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return new Published(leafletId, draft.Value);
    }

    private async Task<Guid> AttachmentAsync(World world, PharmacyAttachmentClassification classification)
    {
        var attachment = PharmacyAttachment.Create(
            PharmacyAttachmentOwner.PatientLeafletVersion, Guid.NewGuid(), classification,
            "leaflet.pdf", "application/pdf", 2048, new string('a', 64), "local", "leaflets/leaflet.pdf",
            world.PharmacistId, _clock.UtcNow);

        _fixture.DbContext.PharmacyAttachments.Add(attachment);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return attachment.Id;
    }

    public void Dispose() => _fixture.Dispose();
}
