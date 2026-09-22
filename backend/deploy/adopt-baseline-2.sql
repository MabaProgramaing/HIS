-- HIS-134: move an existing database from the first baseline (and Phase 15's migrations) onto the
-- second squashed baseline.
--
-- This is the same shape as adopt-baseline.sql, one link further along the chain. Run it AFTER
-- migrate-baseline-1-idempotent.sql and BEFORE the application starts. It is idempotent and safe on
-- every database:
--
--   * "__EFMigrationsHistory" missing or empty     -> nothing happens; the application's normal
--     migration run creates the schema from 20260922012142_Baseline2 itself.
--   * the Baseline2 row is already there           -> nothing happens.
--   * the LAST retired migration row is there      -> the 30 retired rows are replaced by the one
--     Baseline2 row, so EF sees the database as "at Baseline2" and applies only what came after it.
--   * the last retired row is NOT there            -> nothing happens, deliberately. The database is
--     behind and migrate-baseline-1-idempotent.sql must run first; leaving the history alone keeps
--     EF from mistaking a half-migrated schema for a complete one.
--
-- A database still on the pre-HIS-060 legacy history is untouched by this script: it does not have
-- the last retired row, so the third branch above returns. adopt-baseline.sql runs first and brings
-- it to 20260920173243_Baseline; the idempotent script then carries it through Phase 15.
--
-- The three ids below are the only place they need to agree: MigrationBaselineTests checks them
-- against deploy/baseline-1-migration-ids.txt and the migrations assembly.
DO $adopt$
DECLARE
    last_retired constant text := '20260921212914_AddPharmacyBreakGlass';
    baseline     constant text := '20260922012142_Baseline2';
    tool_version constant text := '10.0.11';
BEGIN
    -- Unqualified on purpose: EF creates and reads the table through the search_path, so this
    -- must resolve it the same way the idempotent script and the application do.
    IF to_regclass('"__EFMigrationsHistory"') IS NULL THEN
        RAISE NOTICE 'adopt-baseline-2: no migration history; Baseline2 will be applied normally.';
        RETURN;
    END IF;

    IF EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = baseline) THEN
        RAISE NOTICE 'adopt-baseline-2: already on %; nothing to do.', baseline;
        RETURN;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = last_retired) THEN
        RAISE NOTICE 'adopt-baseline-2: % not applied; run migrate-baseline-1-idempotent.sql first. Nothing changed.', last_retired;
        RETURN;
    END IF;

    -- Every retired id sorts before Baseline2 (they are timestamp-prefixed and Baseline2 was
    -- generated after the last of them); anything after it is a real, newer migration. The legacy
    -- ids retired by adopt-baseline.sql sort before these, so this one DELETE also clears any of
    -- them a database somehow still carries.
    DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" <= last_retired;

    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES (baseline, tool_version);

    RAISE NOTICE 'adopt-baseline-2: history through % replaced by %.', last_retired, baseline;
END
$adopt$;
