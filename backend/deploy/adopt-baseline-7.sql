-- Link 7: move an existing database from the sixth baseline (and the nine migrations that followed
-- it) onto the seventh squashed baseline.
--
-- This is the same shape as adopt-baseline.sql and adopt-baseline-2.sql .. adopt-baseline-6.sql, one
-- link further along the chain. Run it AFTER migrate-baseline-6-idempotent.sql and BEFORE the
-- application starts. It is idempotent and safe on every database:
--
--   * "__EFMigrationsHistory" missing or empty     -> nothing happens; the application's normal
--     migration run creates the schema from 20261006074411_Baseline7 itself.
--   * the Baseline7 row is already there           -> nothing happens.
--   * the LAST retired migration row is there      -> the 10 retired rows are replaced by the one
--     Baseline7 row, so EF sees the database as "at Baseline7" and applies only what came after it.
--   * the last retired row is NOT there            -> nothing happens, deliberately. The database is
--     behind and migrate-baseline-6-idempotent.sql must run first; leaving the history alone keeps
--     EF from mistaking a half-migrated schema for a complete one.
--
-- A database on any earlier history is untouched by this script: it does not have the last retired
-- row, so the third branch above returns. The earlier links run first and carry it here.
--
-- WHY THIS LINK EXISTS. The routine kind. PR #130 (timeline and notification message keys) took the
-- Migrations folder to 689,025 lines across 22 files, past both the 500,000-line squash trigger and
-- the 600,000-line compile budget (MigrationBaselineTests). No schema change and no defect fixed: this
-- squash folds Baseline6 and the nine migrations after it (ClinicAppointments through
-- NotificationMessageKeys) into Baseline7. After the squash the folder is about 162,000 lines across
-- 4 files.
--
-- The three ids below are the only place they need to agree: MigrationBaselineTests checks them
-- against deploy/baseline-6-migration-ids.txt and the migrations assembly.
DO $adopt$
DECLARE
    last_retired constant text := '20261005185800_NotificationMessageKeys';
    baseline     constant text := '20261006074411_Baseline7';
    tool_version constant text := '10.0.11';
BEGIN
    -- Unqualified on purpose: EF creates and reads the table through the search_path, so this
    -- must resolve it the same way the idempotent script and the application do.
    IF to_regclass('"__EFMigrationsHistory"') IS NULL THEN
        RAISE NOTICE 'adopt-baseline-7: no migration history; Baseline7 will be applied normally.';
        RETURN;
    END IF;

    IF EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = baseline) THEN
        RAISE NOTICE 'adopt-baseline-7: already on %; nothing to do.', baseline;
        RETURN;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = last_retired) THEN
        RAISE NOTICE 'adopt-baseline-7: % not applied; run migrate-baseline-6-idempotent.sql first. Nothing changed.', last_retired;
        RETURN;
    END IF;

    -- Every retired id sorts before Baseline7 (it was generated after the last of them), so this
    -- single DELETE also clears the ids retired by the six earlier adopt scripts if a database
    -- somehow still carries them.
    DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" <= last_retired;

    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES (baseline, tool_version);

    RAISE NOTICE 'adopt-baseline-7: history through % replaced by %.', last_retired, baseline;
END
$adopt$;
