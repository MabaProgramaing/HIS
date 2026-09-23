-- HIS-141: move an existing database from the second baseline (and the eleven migrations that
-- followed it) onto the third squashed baseline.
--
-- This is the same shape as adopt-baseline.sql and adopt-baseline-2.sql, one link further along the
-- chain. Run it AFTER migrate-baseline-2-idempotent.sql and BEFORE the application starts. It is
-- idempotent and safe on every database:
--
--   * "__EFMigrationsHistory" missing or empty     -> nothing happens; the application's normal
--     migration run creates the schema from 20260922175616_Baseline3 itself.
--   * the Baseline3 row is already there           -> nothing happens.
--   * the LAST retired migration row is there      -> the 12 retired rows are replaced by the one
--     Baseline3 row, so EF sees the database as "at Baseline3" and applies only what came after it.
--   * the last retired row is NOT there            -> nothing happens, deliberately. The database is
--     behind and migrate-baseline-2-idempotent.sql must run first; leaving the history alone keeps
--     EF from mistaking a half-migrated schema for a complete one.
--
-- A database on either earlier history is untouched by this script: it does not have the last
-- retired row, so the third branch above returns. The earlier links run first and carry it here.
--
-- The three ids below are the only place they need to agree: MigrationBaselineTests checks them
-- against deploy/baseline-2-migration-ids.txt and the migrations assembly.
DO $adopt$
DECLARE
    last_retired constant text := '20260922165600_AddPatientLeaflets';
    baseline     constant text := '20260922175616_Baseline3';
    tool_version constant text := '10.0.11';
BEGIN
    -- Unqualified on purpose: EF creates and reads the table through the search_path, so this
    -- must resolve it the same way the idempotent script and the application do.
    IF to_regclass('"__EFMigrationsHistory"') IS NULL THEN
        RAISE NOTICE 'adopt-baseline-3: no migration history; Baseline3 will be applied normally.';
        RETURN;
    END IF;

    IF EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = baseline) THEN
        RAISE NOTICE 'adopt-baseline-3: already on %; nothing to do.', baseline;
        RETURN;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = last_retired) THEN
        RAISE NOTICE 'adopt-baseline-3: % not applied; run migrate-baseline-2-idempotent.sql first. Nothing changed.', last_retired;
        RETURN;
    END IF;

    -- Every retired id sorts before Baseline3 (they are timestamp-prefixed and Baseline3 was
    -- generated after the last of them); anything after it is a real, newer migration. The ids
    -- retired by the two earlier adopt scripts sort before these, so this one DELETE also clears
    -- any of them a database somehow still carries.
    DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" <= last_retired;

    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES (baseline, tool_version);

    RAISE NOTICE 'adopt-baseline-3: history through % replaced by %.', last_retired, baseline;
END
$adopt$;
