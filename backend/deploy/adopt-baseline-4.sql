-- HIS-173: move an existing database from the third baseline (and the eight migrations that
-- surrounded it) onto the fourth squashed baseline.
--
-- This is the same shape as adopt-baseline.sql, adopt-baseline-2.sql and adopt-baseline-3.sql, one
-- link further along the chain. Run it AFTER migrate-baseline-3-idempotent.sql and BEFORE the
-- application starts. It is idempotent and safe on every database:
--
--   * "__EFMigrationsHistory" missing or empty     -> nothing happens; the application's normal
--     migration run creates the schema from 20260923204326_Baseline4 itself.
--   * the Baseline4 row is already there           -> nothing happens.
--   * the LAST retired migration row is there      -> the 9 retired rows are replaced by the one
--     Baseline4 row, so EF sees the database as "at Baseline4" and applies only what came after it.
--   * the last retired row is NOT there            -> nothing happens, deliberately. The database is
--     behind and migrate-baseline-3-idempotent.sql must run first; leaving the history alone keeps
--     EF from mistaking a half-migrated schema for a complete one.
--
-- A database on any earlier history is untouched by this script: it does not have the last retired
-- row, so the third branch above returns. The earlier links run first and carry it here.
--
-- WHY THIS LINK EXISTS, WHICH IS DIFFERENT FROM THE OTHER THREE. The first three squashes were done
-- because the Migrations folder had grown until GreenLand.Persistence needed more than 3 GB to
-- compile. This one was due for that reason too -- the folder stood at 536,217 lines, 89.4 % of the
-- 600,000 budget, with one migration of headroom -- but it also fixes a defect that had already
-- shipped: 20260913234330_AddPurchaseInvoiceGoodsReceiptLink was dated 13 September and sorted
-- BEFORE 20260922175616_Baseline3, because `main` created it while `inventory` squashed to Baseline3
-- without it. EF applies migrations in id order, so on an EMPTY database that migration ran first
-- and its first statement -- AddColumn on billing."PurchaseInvoices" -- hit a "billing" schema that
-- Baseline3 had not yet created. A fresh database could not be built at all, and Program.cs migrates
-- on every boot, so a new deployment could not start. Folding it into Baseline4 removes it as a
-- separate, wrongly-ordered link; there is nothing left to sort incorrectly.
--
-- The three ids below are the only place they need to agree: MigrationBaselineTests checks them
-- against deploy/baseline-3-migration-ids.txt and the migrations assembly.
DO $adopt$
DECLARE
    last_retired constant text := '20260923201035_OutboxDeadLettering';
    baseline     constant text := '20260923204326_Baseline4';
    tool_version constant text := '10.0.11';
BEGIN
    -- Unqualified on purpose: EF creates and reads the table through the search_path, so this
    -- must resolve it the same way the idempotent script and the application do.
    IF to_regclass('"__EFMigrationsHistory"') IS NULL THEN
        RAISE NOTICE 'adopt-baseline-4: no migration history; Baseline4 will be applied normally.';
        RETURN;
    END IF;

    IF EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = baseline) THEN
        RAISE NOTICE 'adopt-baseline-4: already on %; nothing to do.', baseline;
        RETURN;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = last_retired) THEN
        RAISE NOTICE 'adopt-baseline-4: % not applied; run migrate-baseline-3-idempotent.sql first. Nothing changed.', last_retired;
        RETURN;
    END IF;

    -- Every retired id sorts before Baseline4 (it was generated after the last of them), so this
    -- single DELETE also clears the ids retired by the three earlier adopt scripts if a database
    -- somehow still carries them -- including 20260913234330_AddPurchaseInvoiceGoodsReceiptLink,
    -- whose whole problem was that it sorted in the wrong place.
    DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" <= last_retired;

    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES (baseline, tool_version);

    RAISE NOTICE 'adopt-baseline-4: history through % replaced by %.', last_retired, baseline;
END
$adopt$;
