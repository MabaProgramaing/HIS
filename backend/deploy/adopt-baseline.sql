-- HIS-060: move an existing database from the legacy migration history onto the squashed baseline.
--
-- Run this AFTER migrate-legacy-idempotent.sql and BEFORE the application starts (or before
-- `dotnet ef database update`). It is idempotent and safe on every database:
--
--   * "__EFMigrationsHistory" missing or empty  -> nothing happens; the application's normal
--     migration run creates the schema from 20260920173243_Baseline itself.
--   * the baseline row is already there         -> nothing happens.
--   * the LAST legacy migration row is there    -> the 188 legacy rows are replaced by the one
--     baseline row, so EF sees the database as "at Baseline" and applies only what came after it.
--   * the last legacy row is NOT there          -> nothing happens, deliberately. The database is
--     behind the legacy history and migrate-legacy-idempotent.sql must run first; leaving the
--     history alone keeps EF from mistaking a half-migrated schema for a complete one.
--
-- The three ids below are the only place they need to agree: MigrationBaselineTests checks them
-- against deploy/legacy-migration-ids.txt and the migrations assembly.
DO $adopt$
DECLARE
    last_legacy  constant text := '20260914202859_AddUserUiPreferences';
    baseline     constant text := '20260920173243_Baseline';
    tool_version constant text := '10.0.11';
BEGIN
    -- Unqualified on purpose: EF creates and reads the table through the search_path, so this
    -- must resolve it the same way the legacy script and the application do.
    IF to_regclass('"__EFMigrationsHistory"') IS NULL THEN
        RAISE NOTICE 'adopt-baseline: no migration history; the baseline will be applied normally.';
        RETURN;
    END IF;

    IF EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = baseline) THEN
        RAISE NOTICE 'adopt-baseline: already on %; nothing to do.', baseline;
        RETURN;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = last_legacy) THEN
        RAISE NOTICE 'adopt-baseline: % not applied; run migrate-legacy-idempotent.sql first. Nothing changed.', last_legacy;
        RETURN;
    END IF;

    -- Every legacy id sorts before the baseline (they are timestamp-prefixed and the baseline was
    -- generated after the last of them); anything after the baseline is a real, newer migration.
    DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" <= last_legacy;

    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES (baseline, tool_version);

    RAISE NOTICE 'adopt-baseline: legacy history replaced by %.', baseline;
END
$adopt$;
