-- Link 6: move an existing database from the fifth baseline (and the seven migrations that followed
-- it) onto the sixth squashed baseline.
--
-- This is the same shape as adopt-baseline.sql and adopt-baseline-2.sql .. adopt-baseline-5.sql, one
-- link further along the chain. Run it AFTER migrate-baseline-5-idempotent.sql and BEFORE the
-- application starts. It is idempotent and safe on every database:
--
--   * "__EFMigrationsHistory" missing or empty     -> nothing happens; the application's normal
--     migration run creates the schema from 20261004141324_Baseline6 itself.
--   * the Baseline6 row is already there           -> nothing happens.
--   * the LAST retired migration row is there      -> the 8 retired rows are replaced by the one
--     Baseline6 row, so EF sees the database as "at Baseline6" and applies only what came after it.
--   * the last retired row is NOT there            -> nothing happens, deliberately. The database is
--     behind and migrate-baseline-5-idempotent.sql must run first; leaving the history alone keeps
--     EF from mistaking a half-migrated schema for a complete one.
--
-- A database on any earlier history is untouched by this script: it does not have the last retired
-- row, so the third branch above returns. The earlier links run first and carry it here.
--
-- WHY THIS LINK EXISTS. PR #94 (billing financial core domain model) took the Migrations folder to
-- 912,027 lines across 34 files, past both the 500,000-line squash trigger and the 600,000-line
-- compile budget (MigrationBaselineTests). Its nine 20260927* migrations also re-created SalesReturns,
-- which main's 20260930 migrations had already created, so they could not apply to a production
-- database at all. They were replaced by one migration generated from main's snapshot
-- (20261004140236_BillingFinancialCoreDomainModel, the last id retired here), and this squash folds
-- Baseline5, main's six later migrations and that one into Baseline6. After the squash the folder is
-- about 160,000 lines across 4 files.
--
-- The three ids below are the only place they need to agree: MigrationBaselineTests checks them
-- against deploy/baseline-5-migration-ids.txt and the migrations assembly.
DO $adopt$
DECLARE
    last_retired constant text := '20261004140236_BillingFinancialCoreDomainModel';
    baseline     constant text := '20261004141324_Baseline6';
    tool_version constant text := '10.0.11';
BEGIN
    -- Unqualified on purpose: EF creates and reads the table through the search_path, so this
    -- must resolve it the same way the idempotent script and the application do.
    IF to_regclass('"__EFMigrationsHistory"') IS NULL THEN
        RAISE NOTICE 'adopt-baseline-6: no migration history; Baseline6 will be applied normally.';
        RETURN;
    END IF;

    IF EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = baseline) THEN
        RAISE NOTICE 'adopt-baseline-6: already on %; nothing to do.', baseline;
        RETURN;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = last_retired) THEN
        RAISE NOTICE 'adopt-baseline-6: % not applied; run migrate-baseline-5-idempotent.sql first. Nothing changed.', last_retired;
        RETURN;
    END IF;

    -- Every retired id sorts before Baseline6 (it was generated after the last of them), so this
    -- single DELETE also clears the ids retired by the five earlier adopt scripts if a database
    -- somehow still carries them.
    DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" <= last_retired;

    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES (baseline, tool_version);

    RAISE NOTICE 'adopt-baseline-6: history through % replaced by %.', last_retired, baseline;
END
$adopt$;
