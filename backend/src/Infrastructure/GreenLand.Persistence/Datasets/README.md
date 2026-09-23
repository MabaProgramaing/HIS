# Bundled clinical reference datasets

Every file here is embedded in `GreenLand.Persistence` and loaded once by
`ReferenceDatasetSeeder` on API start. Each load is recorded in `ReferenceDatasetLoads` with its
version and source, so a hospital can always see what is in its catalog and where it came from.

**Only openly redistributable data lives here.** Terminologies that require a licence or a signed
agreement — SNOMED CT (member-country licence), WHO ATC/DDD (WHO Collaborating Centre licence),
the full LOINC release (Regenstrief account), commercial drug interaction databases — are *not*
bundled and must not be added without a written licensing decision. The bulk import endpoints exist
so a hospital can load those itself once it holds the licence.

| File | Dataset | Version | Publisher | Terms |
|---|---|---|---|---|
| `icd10cm.tsv.gz` | ICD-10-CM diagnosis classification, 98,186 codes | FY2026 | US CDC / NCHS | US Government work — public domain |
| `cvx.tsv.gz` | CVX vaccine administered codes, 290 codes | 2026 release | US CDC / NCIRD | US Government work — public domain |
| `who-growth.tsv.gz` | WHO Child Growth Standards, 488 rows (4 measures × 2 sexes × 0–60 months) with LMS parameters | 2006 | World Health Organization | Published openly for public-health use; attribution retained on every row |

## Formats

All files are tab-separated, UTF-8, no header row, gzip-compressed.

- `icd10cm.tsv.gz` — `code`, `billableFlag` (1 = billable leaf, 0 = category header), `description`.
  Codes carry the decimal point (`E11.9`), which the CDC order file omits.
- `cvx.tsv.gz` — `cvxCode`, `shortDescription`, `status` (`Active`, `Inactive`, `Non-US`, `Pending`).
- `who-growth.tsv.gz` — `sex`, `measure`, `ageMonths`, `L`, `M`, `S`, `P3`, `P15`, `P50`, `P85`, `P97`.

## Why ICD-10-CM and not WHO ICD-10

WHO's own ICD-10 is not distributable in bulk without going through the ICD API, which needs
registered client credentials. ICD-10-CM is the only complete, freely redistributable ICD-10
release, and it is a superset of WHO ICD-10 at the category and subcategory levels a clinician
picks from. A hospital that licenses WHO ICD-10 or a national edition imports it through the
reference-data import endpoint and deactivates the bundled set — every bundled diagnosis carries
`CodingSystem = http://hl7.org/fhir/sid/icd-10-cm`, so that is a one-query operation.

## Refreshing a dataset

Bump the version constant in `ReferenceDatasetSeeder`, drop in the new file, and the seeder
supersedes the previous `ReferenceDatasetLoad` row and loads the delta. Existing catalog entries are
never overwritten: a hospital's own Arabic names, synonyms and deactivations survive every refresh.
