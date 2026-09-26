-- HIS-229: move an existing database from the fourth baseline (and the six migrations that followed
-- it) onto the fifth squashed baseline.
--
-- This is the same shape as adopt-baseline.sql, adopt-baseline-2.sql, adopt-baseline-3.sql and
-- adopt-baseline-4.sql, one link further along the chain. Run it AFTER
-- migrate-baseline-4-idempotent.sql and BEFORE the application starts. It is idempotent and safe on
-- every database:
--
--   * "__EFMigrationsHistory" missing or empty     -> nothing happens; the application's normal
--     migration run creates the schema from 20260925083141_Baseline5 itself.
--   * the Baseline5 row is already there           -> nothing happens.
--   * the LAST retired migration row is there      -> the 7 retired rows are replaced by the one
--     Baseline5 row, so EF sees the database as "at Baseline5" and applies only what came after it.
--   * the last retired row is NOT there            -> nothing happens, deliberately. The database is
--     behind and migrate-baseline-4-idempotent.sql must run first; leaving the history alone keeps
--     EF from mistaking a half-migrated schema for a complete one.
--
-- A database on any earlier history is untouched by this script: it does not have the last retired
-- row, so the third branch above returns. The earlier links run first and carry it here.
--
-- WHY THIS LINK EXISTS. Purely the routine reason, and that is worth saying plainly: unlike link 4,
-- this squash fixes no defect and changes no schema. The Migrations folder stood at 455,205 lines
-- across 15 files -- 75.9 % of the 600,000 compile budget -- and one more migration would have taken
-- it to roughly 507,000, past the 500,000 line at which
-- MigrationBaselineTests.MigrationsFolder_IsNotYetDueForARoutineSquash fails. That guard exists to
-- make a squash something that gets SCHEDULED rather than scrambled mid-feature, which is what
-- happened when HIS-157 needed one column and found no headroom. It fired; this is the response.
-- After the squash the folder is 143,383 lines across 3 files, 23.9 % of the budget.
--
-- The three ids below are the only place they need to agree: MigrationBaselineTests checks them
-- against deploy/baseline-4-migration-ids.txt and the migrations assembly.
DO $adopt$
DECLARE
    last_retired constant text := '20260925003458_JournalEntrySourceReferenceUnique';
    baseline     constant text := '20260925083141_Baseline5';
    tool_version constant text := '10.0.11';
BEGIN
    -- Unqualified on purpose: EF creates and reads the table through the search_path, so this
    -- must resolve it the same way the idempotent script and the application do.
    IF to_regclass('"__EFMigrationsHistory"') IS NULL THEN
        RAISE NOTICE 'adopt-baseline-5: no migration history; Baseline5 will be applied normally.';
        RETURN;
    END IF;

    IF EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = baseline) THEN
        RAISE NOTICE 'adopt-baseline-5: already on %; nothing to do.', baseline;
        RETURN;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = last_retired) THEN
        RAISE NOTICE 'adopt-baseline-5: % not applied; run migrate-baseline-4-idempotent.sql first. Nothing changed.', last_retired;
        RETURN;
    END IF;

    -- Every retired id sorts before Baseline5 (it was generated after the last of them), so this
    -- single DELETE also clears the ids retired by the four earlier adopt scripts if a database
    -- somehow still carries them.
    DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" <= last_retired;

    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES (baseline, tool_version);

    RAISE NOTICE 'adopt-baseline-5: history through % replaced by %.', last_retired, baseline;
END
$adopt$;
