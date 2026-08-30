using GreenLand.Application.Features.Emr.DecisionSupport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.DecisionSupport;

/// <summary>
/// Loading the knowledge base (spec §61, §62). What matters: codes resolve against the hospital's
/// own catalogs, one bad row rejects the whole file (half a safety knowledge base is worse than
/// none), Replace retires what was active, and retiring a batch switches off exactly the rules it
/// loaded.
/// </summary>
public class DecisionSupportImportTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly AppUser _pharmacist;
    private readonly MedicationDefinition _warfarin;
    private readonly ClinicalCatalogItem _nsaids;

    public DecisionSupportImportTests()
    {
        _pharmacist = AppUser.Create("rph", "hash", PersonName.Create("Lina", "Hassan"), ContactInfo.Create("lina@example.com"));
        _warfarin = MedicationDefinition.Create("WARF", "Warfarin");

        var classCatalog = ClinicalCatalog.Create("therapeutic-class", "Therapeutic Classes", null, null, isSystem: true);
        _nsaids = ClinicalCatalogItem.Create(classCatalog.Id, "ANALGESIC-NSAID", "NSAIDs", null);

        _fixture.DbContext.AppUsers.Add(_pharmacist);
        _fixture.DbContext.MedicationDefinitions.Add(_warfarin);
        _fixture.DbContext.ClinicalCatalogs.Add(classCatalog);
        _fixture.DbContext.ClinicalCatalogItems.Add(_nsaids);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _currentUser.UserId = _pharmacist.Id;
    }

    [Fact]
    public async Task AGoodFileLoadsAndRecordsItsBatch()
    {
        var handler = Handler();

        var result = await handler.Handle(Command(
            interactions: [new InteractionImportRow("WARF", null, null, null, "ANALGESIC-NSAID", null, "Critical",
                "Markedly increased bleeding risk.", "Avoid; add gastric protection if unavoidable.")]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.Applied);
        Assert.Equal(1, result.Value.InteractionCount);

        _fixture.DbContext.ChangeTracker.Clear();
        var rule = await _fixture.DbContext.DrugInteractionRules.SingleAsync();
        Assert.Equal(_warfarin.Id, rule.LeftMedicationDefinitionId);
        Assert.Equal(_nsaids.Id, rule.RightTherapeuticClassItemId);
        Assert.Equal(result.Value.BatchId, rule.ImportBatchId);
        Assert.Equal("Hospital formulary 2026", rule.Source);
    }

    [Fact]
    public async Task OneUnknownCodeRejectsTheWholeFile()
    {
        var handler = Handler();

        var result = await handler.Handle(Command(
            interactions:
            [
                new InteractionImportRow("WARF", null, null, null, "ANALGESIC-NSAID", null, "Critical", "Bleeding.", null),
                new InteractionImportRow("NOPE", null, null, null, "ANALGESIC-NSAID", null, "Critical", "Ghost drug.", null),
            ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.Applied);
        Assert.Single(result.Value.Errors);
        Assert.Contains("NOPE", result.Value.Errors[0].Error);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(0, await _fixture.DbContext.DrugInteractionRules.CountAsync());
        Assert.Equal(0, await _fixture.DbContext.DecisionSupportImportBatches.CountAsync());
    }

    [Fact]
    public async Task ReplaceRetiresWhatWasActiveAndRetiringABatchSwitchesOffItsRules()
    {
        var handler = Handler();

        var first = await handler.Handle(Command(
            interactions: [new InteractionImportRow("WARF", null, null, null, "ANALGESIC-NSAID", null, "Warning", "Old wording.", null)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await handler.Handle(Command(
            mode: "Replace",
            interactions: [new InteractionImportRow("WARF", null, null, null, "ANALGESIC-NSAID", null, "Critical", "New wording.", null)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var rules = await _fixture.DbContext.DrugInteractionRules.ToListAsync();
        Assert.Equal(2, rules.Count);
        Assert.Single(rules, r => r.IsActive);
        Assert.Equal("New wording.", rules.Single(r => r.IsActive).Effect);

        // Retiring the second batch leaves nothing active -- last year's content is already off.
        var retire = new RetireImportBatchCommandHandler(_fixture.DbContext, _clock);
        var retired = await retire.Handle(new RetireImportBatchCommand(second.Value.BatchId!.Value), CancellationToken.None);

        Assert.True(retired.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(0, await _fixture.DbContext.DrugInteractionRules.CountAsync(r => r.IsActive));
        Assert.NotNull(first.Value.BatchId);
    }

    private ImportDecisionSupportRulesCommandHandler Handler() =>
        new(_fixture.DbContext, _currentUser, _clock);

    private static ImportDecisionSupportRulesCommand Command(
        string mode = "Merge",
        IReadOnlyList<InteractionImportRow>? interactions = null) =>
        new("rules.json", "Hospital formulary 2026", mode, interactions ?? [], [], []);

    public void Dispose() => _fixture.Dispose();
}
