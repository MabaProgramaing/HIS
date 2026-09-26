# Clinical-area refactor — shaping the chart around the department

## The problem

The chart carries 39 tabs because the hospital as a whole needs 39. No single clinician does.
A physiotherapist opening a knee rehabilitation case has no use for the MAR, the surgical record or
the immunisation history, and having to look past them on every patient is how the tab that *does*
matter gets missed.

Separately, **why the patient is here was free text**. `Encounter.Reason` was a typed string, so
"fracture", "Fx", "كسر" and "broken leg" were one reason to a clinician and four to a query — and
"show me everyone admitted for a fracture" could not be answered at all.

## The shape

The department of the encounter (`Encounter.DepartmentItemId`, already structured) is the axis.
Choosing it comes first; everything after is scoped by it.

```
choose department  ──►  reasons narrow to that department's list
       │
       └──►  the chart leads with that department's clinical areas
```

## Phases

| # | What | State |
|---|------|-------|
| 1 | Chart adapts to the encounter's department | **Done** |
| 2 | Visit reason becomes a controlled vocabulary scoped by department | **Done, minus the id column** |
| 3 | Move the area profiles from code into an admin-managed table | Not started |
| 4 | Department-specific assessment forms (physiotherapy ROM, strength, function) | Not started |

## Phase 1 — the chart follows the department

`frontend/his-emr/src/app/chart/clinical-area-profile.ts` maps each of the 19 department catalog
codes to the clinical areas that department works in. `patient-chart.page.ts` applies it to the tab
list.

Three rules make this safe, and they are why it is a filter over one fixed list rather than a
per-department chart:

1. **Nothing is ever removed.** The full chart is one click away and the header says so whenever
   anything is folded away. A record that quietly hides half of itself is worse than one that shows
   too much.
2. **`ALWAYS_RELEVANT_TABS` is not negotiable.** Allergies and alerts kill people. They show on an
   orthopaedic chart, a dental chart and a physiotherapy chart alike.
3. **Unknown means show everything.** No encounter, no department on it, or a department nobody has
   profiled yet — all three fall back to the whole chart. Guessing wrong in the direction of showing
   *less* is the only failure here with a clinical cost.

The tab currently being read is also never filtered away underneath the clinician: they navigated
there deliberately.

## Phase 2 — reasons become a controlled vocabulary

A `visit-reason` catalog, seeded with 96 reasons across the 19 departments. It is the one catalog
where the §33 hierarchy carries real meaning: **the parent item is the department, its children are
that department's reasons.** The parent codes deliberately match the `department` catalog codes —
that is the join between "which department is this visit for" and "what it can be for".

`SearchClinicalCatalogItemsQuery` gained an optional `ParentCode`, so the autocomplete asks for one
department's children. An unknown parent narrows to nothing rather than falling back to the whole
catalog: silently widening the list is how a reason from another department gets recorded.

Both places that opened an encounter — the New Visit screen and the in-chart Encounters tab — had
free-text reason boxes. Both are now autocompletes, and the in-chart form's free-text **facility**
and **department** boxes were converted at the same time.

### Deferred: `Encounter.ReasonItemId`

The encounter still stores the reason as **text**, derived from the chosen catalog entry rather than
typed. The structured `ReasonItemId` column that should sit beside it is **not in yet**.

Not a design decision — Windows Smart App Control on the development machine blocks EF's tooling
from loading freshly built assemblies (`0x800711C7`), so `dotnet ef migrations add` could not
generate the migration. Shipping the entity change without its migration would fail the
`has-pending-model-changes` gate and leave the deployed schema behind the model, so the column was
reverted and the rest shipped without it.

What this costs today: the wording is controlled and consistent, but grouping encounters by reason
still means grouping by a string. Picking this up needs, in order:

1. `Encounter.ReasonItemId` (`Guid?`) + FK to `ClinicalCatalogItem`, `Restrict` — mirroring
   `FacilityItemId` and `DepartmentItemId` directly above it.
2. `OpenEncounterCommand.ReasonItemId`, the handler, `EncounterDto` and its two projections.
3. `reasonItemId` on `OpenEncounterRequest` and the two call sites, which already hold the chosen
   `ClinicalLookupItem` and currently drop its id on the floor.

## Phase 3 — profiles as data

The area profiles live in TypeScript because tab relevance is application configuration, not
clinical reference data, and starting there got it in front of clinicians in one pass. It should
become an admin-managed table once the mapping has been argued over by people who actually work in
these departments — which is the point at which a code deploy per adjustment stops being acceptable.

## Phase 4 — department-specific capture

Phase 1 decides *which areas* a department sees. It does not yet change *what a form asks* inside
them. Physiotherapy is the clearest case: range of motion, muscle strength and functional scores are
structured measurements with no home in the chart today.
