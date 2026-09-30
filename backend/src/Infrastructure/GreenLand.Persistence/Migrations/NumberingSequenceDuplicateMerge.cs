namespace GreenLand.Persistence.Migrations;

/// <summary>
/// The statement HIS-239's migration runs immediately before it creates the unique index on
/// <c>hr."NumberingSequences" (SequenceType, FacilityId)</c>.
///
/// <para>
/// <b>Why a migration needs it at all.</b> Until HIS-239 the "only one active sequence per type per facility"
/// rule was enforced only by a pre-check in <c>CreateNumberingSequenceCommandHandler</c>, which two concurrent
/// callers can both pass. Any database that ever lost that race holds duplicates, and
/// <c>CREATE UNIQUE INDEX</c> does not skip them — it fails, and takes the whole deployment with it. So the
/// duplicates are resolved first, in the same migration, or the index cannot be trusted to deploy.
/// </para>
///
/// <para>
/// <b>Which row survives, and why that rule and not "keep the oldest".</b> The highest <c>NextValue</c> wins.
/// A sequence's <c>NextValue</c> is the next number it will issue, so it is also a high-water mark of the
/// numbers already handed out — and <c>Employee.EmployeeNumber</c>,
/// <c>RecruitmentRequisition.RequisitionNumber</c> and <c>PayrollBankBatch.BatchNumber</c> each carry their own
/// unique index. Keeping a row with a <i>lower</i> <c>NextValue</c> would re-issue numbers that already exist
/// and fail at those indexes instead. Ties break on the earliest <c>CreatedAt</c>, then on <c>Id</c>, so the
/// statement is deterministic rather than dependent on physical row order.
/// </para>
///
/// <para>
/// <b>Soft-deleted, not deleted.</b> The losing rows keep their audit trail, and the unique index is filtered
/// on <c>"IsDeleted" = false</c> — the same pairing 152 of this estate's 275 unique indexes already use — so a
/// soft-deleted row neither blocks the index nor is visible to the handler, whose pre-check runs under the
/// global soft-delete query filter. The two agree on which rows exist, which is the point.
/// </para>
///
/// <para>
/// <b>It lives here, as one constant, so the migration and its test cannot drift.</b>
/// <c>NumberingSequenceUniquenessTests</c> drops the index, plants duplicates, runs <b>this exact string</b>
/// and re-creates the index — the only way to prove the deploy path works on a database that has the problem,
/// because once the index exists duplicates can no longer be created to test against.
/// </para>
///
/// <para>
/// <b>Idempotent.</b> On a database with no duplicates it updates zero rows, which is the expected case: every
/// database the HIS-239 runner could reach held <b>zero</b> duplicate groups.
/// </para>
/// </summary>
public static class NumberingSequenceDuplicateMerge
{
    /// <summary>
    /// Note the asymmetry with the index this precedes: <c>PARTITION BY</c> treats two NULL
    /// <c>FacilityId</c> values as <b>the same</b> partition, which is exactly the grouping wanted here,
    /// while a plain unique index would treat them as distinct — which is the whole defect HIS-239 fixes.
    /// </summary>
    public const string Sql = """
        WITH ranked AS (
            SELECT "Id",
                   ROW_NUMBER() OVER (
                       PARTITION BY "SequenceType", "FacilityId"
                       ORDER BY "NextValue" DESC, "CreatedAt" ASC, "Id" ASC) AS rn
            FROM hr."NumberingSequences"
            WHERE "IsDeleted" = false
        )
        UPDATE hr."NumberingSequences" AS s
        SET "IsDeleted" = true,
            "DeletedAt" = now(),
            "DeletedBy" = 'HIS-239 duplicate merge'
        FROM ranked
        WHERE s."Id" = ranked."Id" AND ranked.rn > 1;
        """;
}
