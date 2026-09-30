using System.IO.Compression;
using System.Reflection;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Loads the openly-redistributable reference datasets bundled with this assembly — the ICD-10-CM
/// classification, the CDC's CVX vaccine codes, and the WHO Child Growth Standards. See
/// Datasets/README.md for each one's publisher, version and licence.
///
/// This does NOT run with the startup seeders. Together the datasets are about a hundred thousand
/// rows, and the deploy pipeline gives the API 150 seconds to answer /health/ready — blocking the
/// boot on a first load would turn a slow insert into a failed deployment. So it runs behind the
/// app once it is already serving (see ReferenceDataBootstrapper), and every subsequent boot costs
/// one indexed lookup per dataset.
///
/// Loading is additive and never destructive. A code that already exists is left exactly as it is,
/// so a hospital's own Arabic names, synonyms, display order and deactivations survive both a
/// re-run and a version refresh. That is the same promise <see cref="ClinicalReferenceSeeder"/>
/// makes, for the same reason: reference data a deployment can silently rewrite is not reference
/// data a clinician can trust.
/// </summary>
public static class ReferenceDatasetSeeder
{
    private const int ChunkSize = 2_000;

    private const string Icd10CmCode = "icd10cm";
    private const string Icd10CmVersion = "FY2026";
    private const string Icd10CmSource = "US CDC / NCHS, ICD-10-CM FY2026 — US Government work, public domain";

    private const string CvxCode = "cvx";
    private const string CvxVersion = "2026";
    private const string CvxSource = "US CDC / NCIRD, CVX vaccine administered codes — US Government work, public domain";

    private const string WhoGrowthCode = "who-growth-standards";
    private const string WhoGrowthVersion = "2006";
    private const string WhoGrowthSource = "WHO Child Growth Standards 2006 (0–60 months, LMS parameters)";

    public static async Task LoadAsync(
        ApplicationDbContext dbContext,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        await LoadIcd10CmAsync(dbContext, logger, cancellationToken);
        await LoadCvxAsync(dbContext, logger, cancellationToken);
        await LoadWhoGrowthAsync(dbContext, logger, cancellationToken);
    }

    // ---------------------------------------------------------------- ICD-10-CM

    private static async Task LoadIcd10CmAsync(
        ApplicationDbContext dbContext, ILogger logger, CancellationToken cancellationToken)
    {
        if (await AlreadyLoadedAsync(dbContext, Icd10CmCode, Icd10CmVersion, cancellationToken))
            return;

        logger.LogInformation("Loading ICD-10-CM {Version} into the diagnosis catalog…", Icd10CmVersion);

        var existing = await dbContext.DiagnosisDefinitions.AsNoTracking()
            .Select(d => d.Code)
            .ToListAsync(cancellationToken);

        var known = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);

        var loaded = 0;
        var skipped = 0;
        var batch = new List<DiagnosisDefinition>(ChunkSize);

        foreach (var fields in ReadDataset("icd10cm.tsv.gz", 3))
        {
            var code = fields[0];
            var isBillable = fields[1] == "1";
            var description = fields[2];

            if (!known.Add(code))
            {
                skipped++;
                continue;
            }

            batch.Add(DiagnosisDefinition.Create(
                code,
                description,
                nameAr: null,
                chapter: Icd10Chapter(code),
                synonymsCsv: null,
                standardCode: code,
                codingSystem: CodingSystems.Icd10Cm,
                codingSystemVersion: Icd10CmVersion,
                isBillable: isBillable));

            if (batch.Count < ChunkSize)
                continue;

            loaded += await FlushAsync(dbContext, batch, cancellationToken);
        }

        loaded += await FlushAsync(dbContext, batch, cancellationToken);

        await RecordLoadAsync(dbContext, Icd10CmCode, Icd10CmVersion, Icd10CmSource, loaded, skipped, cancellationToken);

        logger.LogInformation(
            "ICD-10-CM {Version}: {Loaded} codes added, {Skipped} already present.", Icd10CmVersion, loaded, skipped);
    }

    /// <summary>
    /// The ICD-10 chapter a code belongs to, derived from its own range. Chapters are the one piece
    /// of structure the flat release file does not carry, and they are what makes a catalog of a
    /// hundred thousand codes browsable rather than merely searchable.
    /// </summary>
    private static string? Icd10Chapter(string code)
    {
        if (code.Length < 3 || !char.IsLetter(code[0]))
            return null;

        var letter = char.ToUpperInvariant(code[0]);

        // The numeric part decides only where a letter's range is split across two chapters.
        _ = int.TryParse(code.AsSpan(1, 2), out var number);

        return letter switch
        {
            'A' or 'B' => "Certain infectious and parasitic diseases",
            'C' => "Neoplasms",
            'D' => number <= 49 ? "Neoplasms" : "Diseases of the blood and blood-forming organs",
            'E' => "Endocrine, nutritional and metabolic diseases",
            'F' => "Mental, behavioural and neurodevelopmental disorders",
            'G' => "Diseases of the nervous system",
            'H' => number <= 59 ? "Diseases of the eye and adnexa" : "Diseases of the ear and mastoid process",
            'I' => "Diseases of the circulatory system",
            'J' => "Diseases of the respiratory system",
            'K' => "Diseases of the digestive system",
            'L' => "Diseases of the skin and subcutaneous tissue",
            'M' => "Diseases of the musculoskeletal system and connective tissue",
            'N' => "Diseases of the genitourinary system",
            'O' => "Pregnancy, childbirth and the puerperium",
            'P' => "Certain conditions originating in the perinatal period",
            'Q' => "Congenital malformations and chromosomal abnormalities",
            'R' => "Symptoms, signs and abnormal clinical findings",
            'S' or 'T' => "Injury, poisoning and other external causes",
            'U' => "Codes for special purposes",
            'V' or 'W' or 'X' or 'Y' => "External causes of morbidity",
            'Z' => "Factors influencing health status and contact with health services",
            _ => null,
        };
    }

    // ---------------------------------------------------------------------- CVX

    private static async Task LoadCvxAsync(
        ApplicationDbContext dbContext, ILogger logger, CancellationToken cancellationToken)
    {
        if (await AlreadyLoadedAsync(dbContext, CvxCode, CvxVersion, cancellationToken))
            return;

        var catalogId = await dbContext.ClinicalCatalogs.AsNoTracking()
            .Where(c => c.Code == "vaccine")
            .Select(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (catalogId == Guid.Empty)
        {
            logger.LogWarning("The vaccine catalog does not exist yet; CVX load deferred to the next start.");
            return;
        }

        logger.LogInformation("Loading CVX {Version} into the vaccine catalog…", CvxVersion);

        var existingCodes = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Where(i => i.CatalogId == catalogId)
            .Select(i => i.Code)
            .ToListAsync(cancellationToken);

        var known = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);

        var loaded = 0;
        var skipped = 0;
        var order = 1_000;
        var batch = new List<ClinicalCatalogItem>(ChunkSize);
        var retired = new List<ClinicalCatalogItem>();

        foreach (var fields in ReadDataset("cvx.tsv.gz", 3))
        {
            var cvx = fields[0];
            var description = fields[1];
            var status = fields[2];
            var itemCode = $"CVX-{cvx}";

            if (!known.Add(itemCode))
            {
                skipped++;
                continue;
            }

            order += 10;

            var item = ClinicalCatalogItem.Create(
                catalogId,
                itemCode,
                description,
                nameAr: null,
                descriptionEn: null,
                descriptionAr: null,
                parentId: null,
                synonymsCsv: cvx,
                standardCode: cvx,
                codingSystem: CodingSystems.Cvx,
                displayOrder: order);

            // CDC retires a CVX code when its formulation should no longer be reported. Loading it
            // deactivated keeps historical records resolvable without offering it for new doses.
            if (!string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase))
                retired.Add(item);

            batch.Add(item);

            if (batch.Count < ChunkSize)
                continue;

            loaded += await FlushAsync(dbContext, batch, cancellationToken);
        }

        loaded += await FlushAsync(dbContext, batch, cancellationToken);

        foreach (var item in retired)
            item.Deactivate();

        if (retired.Count > 0)
        {
            dbContext.ClinicalCatalogItems.UpdateRange(retired);
            await dbContext.SaveChangesAsync(cancellationToken);
            dbContext.ChangeTracker.Clear();
        }

        await RecordLoadAsync(dbContext, CvxCode, CvxVersion, CvxSource, loaded, skipped, cancellationToken);

        logger.LogInformation(
            "CVX {Version}: {Loaded} vaccine codes added ({Retired} retired by CDC), {Skipped} already present.",
            CvxVersion, loaded, retired.Count, skipped);
    }

    // ------------------------------------------------------------- WHO growth

    private static async Task LoadWhoGrowthAsync(
        ApplicationDbContext dbContext, ILogger logger, CancellationToken cancellationToken)
    {
        if (await AlreadyLoadedAsync(dbContext, WhoGrowthCode, WhoGrowthVersion, cancellationToken))
            return;

        if (await dbContext.GrowthReferences.AsNoTracking().AnyAsync(cancellationToken))
        {
            logger.LogInformation("Growth references are already present; the bundled WHO standards were not loaded.");
            await RecordLoadAsync(dbContext, WhoGrowthCode, WhoGrowthVersion, WhoGrowthSource, 0, 0, cancellationToken);
            return;
        }

        logger.LogInformation("Loading WHO Child Growth Standards {Version}…", WhoGrowthVersion);

        var rows = new List<GrowthReference>();

        foreach (var fields in ReadDataset("who-growth.tsv.gz", 11))
        {
            var sex = fields[0] switch
            {
                "boys" => BiologicalSex.Male,
                "girls" => BiologicalSex.Female,
                _ => (BiologicalSex?)null,
            };

            if (sex is not { } biologicalSex
                || !Enum.TryParse<GrowthMeasure>(fields[1], out var measure)
                || !int.TryParse(fields[2], out var ageMonths))
                continue;

            rows.Add(GrowthReference.Create(
                biologicalSex,
                measure,
                ageMonths,
                Number(fields[6]),
                Number(fields[7]),
                Number(fields[8]),
                Number(fields[9]),
                Number(fields[10]),
                WhoGrowthSource,
                Number(fields[3]),
                Number(fields[4]),
                Number(fields[5])));
        }

        var loaded = await FlushAsync(dbContext, rows, cancellationToken);

        await RecordLoadAsync(dbContext, WhoGrowthCode, WhoGrowthVersion, WhoGrowthSource, loaded, 0, cancellationToken);

        logger.LogInformation("WHO Child Growth Standards {Version}: {Loaded} rows loaded.", WhoGrowthVersion, loaded);
    }

    // ------------------------------------------------------------------ shared

    private static async Task<bool> AlreadyLoadedAsync(
        ApplicationDbContext dbContext, string datasetCode, string version, CancellationToken cancellationToken) =>
        await dbContext.ReferenceDatasetLoads.AsNoTracking()
            .AnyAsync(l => l.DatasetCode == datasetCode && l.Version == version && l.IsCurrent, cancellationToken);

    private static async Task RecordLoadAsync(
        ApplicationDbContext dbContext, string datasetCode, string version, string source,
        int loaded, int skipped, CancellationToken cancellationToken)
    {
        var previous = await dbContext.ReferenceDatasetLoads
            .Where(l => l.DatasetCode == datasetCode && l.IsCurrent)
            .ToListAsync(cancellationToken);

        foreach (var load in previous)
            load.Supersede();

        dbContext.ReferenceDatasetLoads.Add(
            ReferenceDatasetLoad.Create(datasetCode, version, source, loaded, skipped, DateTimeOffset.UtcNow));

        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();
    }

    /// <summary>
    /// Writes one chunk and forgets it. Clearing the change tracker between chunks is what keeps a
    /// hundred-thousand-row load flat in memory instead of linear — EF holds every tracked entity
    /// alive otherwise, and this runs on a small server.
    /// </summary>
    private static async Task<int> FlushAsync<T>(
        ApplicationDbContext dbContext, List<T> batch, CancellationToken cancellationToken) where T : class
    {
        if (batch.Count == 0)
            return 0;

        var count = batch.Count;

        dbContext.Set<T>().AddRange(batch);
        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();
        batch.Clear();

        return count;
    }

    /// <summary>Streams one embedded gzipped TSV, yielding only rows with the expected column count.</summary>
    private static IEnumerable<string[]> ReadDataset(string fileName, int expectedColumns)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));

        if (resourceName is null)
            throw new InvalidOperationException($"The bundled dataset '{fileName}' is missing from the assembly.");

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);

        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0)
                continue;

            var fields = line.Split('\t');

            if (fields.Length == expectedColumns)
                yield return fields;
        }
    }

    private static decimal Number(string value) =>
        decimal.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0m;
}
