# Phase 20 — Performance Engineering — Blueprint

Runbook heading: "Benchmark: Patient chart load, Timeline, Lab history, Imaging history, Search,
Concurrent users. Fix bottlenecks based on evidence." Per Decision #15, read the detailed numbered
spec sections: §94 (Database Design), §97 (Search), §98 (Patient Chart Performance), §99 (Caching).

## 1. Scope decision

This is an evidence-first phase by its own explicit instruction ("fix bottlenecks based on
evidence") — the discipline is to measure against realistic data volumes with real Postgres, not
guess at optimizations or add infrastructure (indexes, caching) speculatively. A benchmark that
finds no real bottleneck at realistic scale is a legitimate, honest Phase 20 output, not a failure
to find work to do.

- **§98 Patient Chart Performance** ("do NOT load everything simultaneously... lazy tabs...
  opening the chart must not query tens of thousands of rows without limits") is **already the
  established architecture**, confirmed by `patient-chart.page.ts`'s own doc-comment citing this
  exact spec section since early in the build: every tab loads on first activation, every list
  query is cursor-paginated (`CursorPagedResult<T>`, one considered exception —
  `PregnancyRecord`, Decision from Phase 16 — bounded by real cardinality). Verify this holds under
  a realistic multi-year patient history, don't rebuild it.
- **§94 Database Design** ("use indexes based on actual query patterns... do not index every
  column automatically... evaluate query plans") — run `EXPLAIN ANALYZE` against the real,
  now-19-phases-large query surface with realistic row counts, not assumption.
- **§97 Search** — this build has exactly one search endpoint (`SearchPatientsQuery`, MRN/name/
  national-ID substring match). The broader list in §97 (diagnoses/notes/procedures/labs/imaging/
  medications/documents/encounters — a unified cross-entity clinical search) **does not exist
  anywhere in this codebase** and building it would be a substantial new feature (its own bounded
  context, #47 Clinical Search, never assigned its own phase in the 22-phase runbook) — out of
  proportion for a "benchmark and fix" phase. Scope: benchmark and, if evidence warrants, fix the
  one search endpoint that exists; document the broader feature as a real, named gap.
- **§99 Caching** — EMR has zero caching today (every query hits Postgres directly). §99's own
  warning ("never allow stale data to conceal critical changes") means caching is something to add
  only when evidence justifies it for specifically-safe data, never speculatively. Decide based on
  what the benchmark actually shows.

## 2. Method

Seed a **realistic multi-year single-patient history** directly via SQL (`generate_series`-based
bulk insert, not one-row-at-a-time HTTP calls — this tests query performance against a realistic
row count, not business logic, which the 472-test suite already covers) into a disposable
benchmark patient, then run `EXPLAIN (ANALYZE, BUFFERS)` against the real queries the patient-chart
page and its tabs actually issue, plus wall-clock HTTP timing via the booted API. Compare against
existing indexes; add an index only where the plan shows a sequential scan on a
realistically-sized table for a query pattern this build actually issues.

## 3. What does not get built (explicit gap summary)

| Item | Status | Why |
|---|---|---|
| Unified cross-entity clinical search (§97's full list) | Not done | A substantial, un-scoped new feature (its own bounded context, #47), not benchmark/fix work |
| Caching layer | Not built unless evidence justifies it | §99 explicitly warns against speculative caching of clinical data |
