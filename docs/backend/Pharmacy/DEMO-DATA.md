# Pharmacy demonstration data

`PharmacyDemoSeeder` fills the pharmacy boards on a development install, so the module can be judged
by what it does rather than by a row of empty columns. Added in HIS-131.

An empty board and a broken board look identical. Every pharmacy screen built across phases 15 and 16
renders correctly against an empty database and shows nothing at all, which is why this exists.

## What it is, and what it is not

It seeds **activity**: stock on the shelf, a ward floor-stock list, a crash trolley, a queue caught
mid-shift, controlled-register movements, and a recall being worked.

It seeds **no reference data**, and this is the rule that matters most. Three other seeders already
own the vocabularies, and this one looks every value up by code:

| What | Owned by | Why it is there and not here |
|---|---|---|
| Dose forms, controlled categories, reason lists | `PharmacyReferenceSeeder` | Pharmacy's own governed vocabularies |
| **Routes of administration** | `ClinicalReferenceSeeder` | Shared clinical data on purpose, so a route means the same thing to the prescriber and to the pharmacist |
| **Items**, item categories, units of measure | `InventorySeeder` | Inventory master data; a medication product points at an inventory item — see *One catalogue, not two* below |
| Label templates | `PharmacyLabelTemplateSeeder` | So the first print on a fresh install has a template |

If any of those is missing, the block that needed it is **skipped**. A demo seeder that invented a
second definition of a governed concept would leave that duplicate behind permanently, long after
anyone remembered the demo — which is worse than an empty board.

## One catalogue, not two

The seeder originally created four inventory items of its own, prefixed `DEMO-`. That gave a
development install **two parallel catalogues**: a second Amoxicillin, a second Paracetamol and — the
one that actually mattered — a second Morphine, so the controlled register and the inventory ledger
were describing different stock under the same name. Pharmacy availability showed one set of items
and the inventory stock overview showed the other. None of the `DEMO-` items carried an Arabic name
either, so the Arabic UI fell back to English for exactly the rows pharmacy cared about.

`MedicationProduct` is explicit that this is not how it is meant to work: `InventoryItemId` is "the
single link to the enterprise Inventory", and the entity refuses to be created without one, because
*a product with no stock item cannot be dispensed*.

So the dispensable products now name `InventorySeeder`'s own `ITM-` rows:

| Inventory item | Dispensed as | Notes |
|---|---|---|
| `ITM-AMOX250` | Amoxicillin / Demoxil | |
| `ITM-PARA500` | Paracetamol / Demofen | |
| `ITM-MORPH` | Morphine / Demorphine | Controlled, high alert |
| `ITM-VANCO` | Vancomycin / Demomycin | High alert; lot expires inside the near-expiry window |
| `ITM-CEFTRI` | Ceftriaxone / Democeph | |
| `ITM-INSUL` | Insulin Glargine / Demoglar | High alert; cold chain in inventory |
| `ITM-FENT` | Fentanyl / Demofent | Controlled, high alert |
| `ITM-KCL` | Potassium Chloride / Demokal | High alert |

Brand names stay invented — a real trademark has no business in seed data — while the generic name,
the controlled flag, the high-alert flag and the dose and route are the real clinical facts the
screens are there to react to.

Two tests hold the join together: one asserts every item code the pharmacy asks for is a code
`InventorySeeder` defines, and one asserts the two tables inside the seeder (what is stocked, and
what is dispensed) name exactly the same items. The first matters because the seeder still *falls
back* to creating an item it cannot find — which is what lets the SQLite test fixture work, since
`InventorySeeder` cannot run there — and without the test that fallback would quietly recreate the
split the next time someone added a product.

## It never runs against a live hospital

There are two gates, and they are deliberately not the same gate twice.

1. **At the call site.** `Program.cs` already had a `IsDevelopment()` block around `InventorySeeder`
   for exactly this reason. The pharmacy demo seeder joined that existing block; no second flag or
   configuration switch was introduced.
2. **In the seeder.** `SeedAsync` takes the environment name and throws if it is `Production`,
   case-insensitively.

The second is not redundancy for its own sake. A call-site `if` protects the application's own
startup and nothing else: a test, a console tool or a future background job calling `SeedAsync`
directly would sail straight past it. Reference data can safely reach a live hospital, which is why
the other seeders run unconditionally. **Invented patients, invented controlled-drug movements and an
invented recall cannot**, and a guard that exists only at one call site is one refactor away from not
existing.

To switch the demo data off, run the API in any environment other than `Development` — the same
switch that already controls the inventory demo data.

## Re-running is safe

Every block looks for its natural key first and returns the existing row untouched. The seeder runs
on every development boot, so a second pass that added rows would double the demo data on every
restart. Two tests hold that line: one asserts the counts are identical after a second pass, and one
renames a seeded row by hand and asserts the next run leaves the new name alone — a hospital trying
the module out should not have its edits reverted at breakfast.

## The natural keys

Everything the seeder creates is prefixed so it can be recognised and removed:

| Key | What |
|---|---|
| `DEMO-W1` | Ward |
| `PH-DEMO` | Inventory warehouse |
| `PH-DEMO-MAIN`, `PH-DEMO-WARD` | Pharmacy locations |
| `DEMO-AMOX-250`, `DEMO-PARA-500`, … | Medication concepts (the items they are stocked as are Inventory's `ITM-` rows, not this seeder's) |
| `DEMO-…-P` | Medication products |
| `DEMO-CRASH`, `DEMO-CRASH-01` | Kit template and kit |
| `DEMO-0001`–`DEMO-0008` | Demo patients, keyed on national id (the MRN is generated by the entity) — one per dispensable medicine, so the queue opens looking like a shift in progress |
| `RCL-DEMO-0001` | Recall |

## Extending it

Append a block that follows the same shape: find by natural key, return early if it exists, create
otherwise. Look up any vocabulary value rather than creating one. If a block needs something a
different module owns, skip it when absent instead of faking it — and say so in a comment, so the
next reader knows the gap is a decision and not an oversight.
