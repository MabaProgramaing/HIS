using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The segregation-of-duties matrix (spec §47; HIS-099), as a test.
///
/// Every pair the spec names, asserted against the records themselves rather than against role
/// definitions. Role separation says a technician is not a pharmacist; this says that even a person
/// holding both hats cannot be both halves of the same act — which is the failure the separation
/// exists to prevent, and the one a role model cannot catch.
///
/// Two of these pairs were unenforced until HIS-099 and are named in the LOG.
/// </summary>
public class PharmacySegregationOfDutiesTests
{
    private static readonly Guid Alice = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Bob = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Carol = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Fact]
    public void Preparer_IsNotTheReleaser()
    {
        var preparation = CompoundedPreparation.Create(
            "BATCH-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Alice, DateTimeOffset.UtcNow, 100m, 100m);

        // The person who made it cannot be the one who says it is fit to leave.
        Assert.Throws<ArgumentException>(() => preparation.Release(Alice, DateTimeOffset.UtcNow));

        preparation.Release(Bob, DateTimeOffset.UtcNow);
        Assert.Equal(PreparationStatus.Released, preparation.Status);
    }

    [Fact]
    public void Custodian_IsNotTheCollectionWitness()
    {
        // A signature that is the custodian's own witnesses nothing.
        Assert.Throws<ArgumentException>(() => ControlledDestruction.Collect(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, DateTimeOffset.UtcNow, Alice, Alice));

        var collected = ControlledDestruction.Collect(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, DateTimeOffset.UtcNow, Alice, Bob);

        Assert.Equal(ControlledDestructionStatus.Collected, collected.Status);
    }

    [Fact]
    public void Destroyer_IsNotTheDestructionWitness()
    {
        // Alice collected it, Bob watched her do it.
        var custody = ControlledDestruction.Collect(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, DateTimeOffset.UtcNow, Alice, Bob);

        // Alice cannot witness her own destruction.
        Assert.Throws<ArgumentException>(() =>
            custody.Destroy(DateTimeOffset.UtcNow, Alice, Alice, null, "CERT-1"));

        // Nor can Bob, and THIS is what HIS-151 added: before it, Bob signing both ends of the chain was
        // accepted here, and this test passed while doing exactly that. A destruction the same pair of
        // people both collected and destroyed is one signature twice, which is what the two-person rule
        // on a controlled drug exists to prevent.
        Assert.Throws<ArgumentException>(() =>
            custody.Destroy(DateTimeOffset.UtcNow, Alice, Bob, null, "CERT-1"));

        // Carol was in neither half of the chain, so she can witness the destruction.
        custody.Destroy(DateTimeOffset.UtcNow, Alice, Carol, null, "CERT-1");
        Assert.Equal(ControlledDestructionStatus.Destroyed, custody.Status);
        Assert.True(custody.IsWitnessedEndToEnd);
    }

    [Fact]
    public void Requester_IsNotTheApprover()
    {
        var request = PharmacyAuthorizationRequest.Create(
            PharmacyAuthorizationKind.NonFormulary, Alice, DateTimeOffset.UtcNow,
            pharmacyOrderId: Guid.NewGuid(), medicationConceptId: Guid.NewGuid(), patientId: Guid.NewGuid());

        request.Submit(DateTimeOffset.UtcNow);

        // Approving your own request is the request answering itself.
        Assert.Throws<ArgumentException>(() =>
            request.Approve(DateTimeOffset.UtcNow, Alice, "Fine by me"));

        request.Approve(DateTimeOffset.UtcNow, Bob, "Agreed at the committee");
        Assert.Equal(PharmacyAuthorizationStatus.Approved, request.Status);
    }

    [Fact]
    public void Counter_DoesNotCloseTheirOwnDiscrepancy()
    {
        var discrepancy = ControlledDrugDiscrepancy.Create(
            "DISC-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), -2m, Alice, DateTimeOffset.UtcNow);

        // The count checking itself is the one thing a controlled-drug register exists to prevent.
        Assert.Throws<ArgumentException>(() => discrepancy.Resolve(
            Guid.NewGuid(), "Miscount at handover", Alice, DateTimeOffset.UtcNow, countedByUserId: Alice));

        discrepancy.Resolve(
            Guid.NewGuid(), "Miscount at handover", Bob, DateTimeOffset.UtcNow, countedByUserId: Alice);

        Assert.True(discrepancy.IsResolved);
    }
}

/// <summary>
/// Every pharmacy table carries a concurrency token (spec §51; HIS-099).
///
/// A guard rather than a list, because a list goes stale the moment somebody adds a table — which is
/// exactly what happened three times in HIS-095, HIS-097 and HIS-098 before this test existed.
/// </summary>
public class PharmacyConcurrencyTokenTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public void EveryPharmacyAggregateCarriesAConcurrencyToken()
    {
        var missing = _fixture.DbContext.Model.GetEntityTypes()
            .Where(e => e.GetSchema() == "pharmacy")
            .Where(e =>
            {
                var rowVersion = e.FindProperty("RowVersion");
                return rowVersion is null || !rowVersion.IsConcurrencyToken;
            })
            .Select(e => e.GetTableName() ?? e.ClrType.Name)
            .OrderBy(name => name)
            .ToList();

        Assert.True(
            missing.Count == 0,
            "Pharmacy tables with no optimistic-concurrency token. Add "
            + "builder.Property(x => x.RowVersion).IsConcurrencyToken() to each configuration:"
            + Environment.NewLine + "  " + string.Join(Environment.NewLine + "  ", missing));
    }

    [Fact]
    public void TheSchemaIsNotEmpty()
    {
        // Guards the guard: a typo in the schema name would make the test above pass vacuously.
        var pharmacyTables = _fixture.DbContext.Model.GetEntityTypes()
            .Count(e => e.GetSchema() == "pharmacy");

        Assert.True(pharmacyTables > 40, $"Expected the pharmacy schema to have many tables; found {pharmacyTables}.");
    }

    public void Dispose() => _fixture.Dispose();
}
