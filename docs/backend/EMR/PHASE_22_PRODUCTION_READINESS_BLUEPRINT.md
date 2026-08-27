# Phase 22 — Production Readiness — Blueprint

Runbook heading: "Review: Security, Reliability, Observability, Backups, Deployment, Migration."
This is the final phase of the 22-phase runbook. Per Decision #15, and per this phase's own closing
position, read the sections that actually define "done" rather than inferring scope from the terse
heading alone: §100 (Availability and Resilience), §101 (Downtime Readiness), §102 (Observability),
§115 (Data Migration Readiness), §116 (Configuration), §135 (**Final Acceptance Target** — the
spec's own concrete, testable definition of a complete EMR), §136 (Final Agent Directive).

## 1. §135 is the real deliverable

§135 states the acceptance test in full: open one patient, and within that one chart understand 28
listed categories of information, then navigate from an anatomical finding (it names the knee and
the liver specifically) through finding → diagnosis → labs/imaging → notes/procedures → follow-up.
**This is not new scope — it's the exact shape of Phase 21's two scenarios**, executed one phase
ago: Scenario 1 (knee → suspected/confirmed ACL diagnosis → MRI → surgery → operative note → rehab
referral → resolution) and Scenario 2 (liver → cirrhosis diagnosis → lab trend → ultrasound →
medication adjustment → hepatology consultation → progress note) are §135's own two named examples,
already proven live against real Postgres with full timeline verification. Re-running them here
would be redundant, not additional verification.

What Phase 22 adds that Phase 21 didn't: a **completeness audit** — confirming every one of §135's
28 listed categories has a real, working, already-verified endpoint behind it, so nothing on the
spec's own final checklist is silently missing. See §2 below.

## 2. What gets executed

1. **§135 completeness audit** — map every one of the 28 listed categories to the specific
   controller/entity that serves it (table in the session summary), confirming each was already
   built and live-verified in its originating phase. Any gap found gets fixed or explicitly named,
   not silently skipped.
2. **§100/§101/§102 review** (not rebuild) — confirmed via code reading, not assumption:
   `Npgsql.EnableRetryOnFailure` (transient DB failure resilience, §100) and Serilog structured
   logging + `UseSerilogRequestLogging()` + OpenTelemetry tracing/metrics (§102) were already wired
   into the platform before EMR work started (Phase 0's own discovery notes). Phase 21's
   `GlobalExceptionHandler` fix already threads `TraceIdentifier` into every error response. §101
   downtime workflows (a documented "downtime documentation procedure") are a real, human-process
   gap, not an application-code one — named, not built.
3. **§115 Data Migration Readiness — confirm the data model, defer the tooling.** The "preserve
   Source/Import time/Original identifier/Historical date/Verification status" requirement is
   already satisfied at the data-model level by the established `IsExternal`/`SourceFacility`
   pattern (`ImagingStudy`, `ClinicalDocument`) and `DocumentVerificationStatus`
   (`ClinicalDocument`, Phase 15) — real historical/imported records already have somewhere to
   record their provenance. A real bulk-migration *tool* (an ETL pipeline from a specific legacy
   system) is not built — same honest-gap reasoning as Phase 18's HL7 v2 deferral: no real source
   system is named anywhere in this build to migrate from.
4. **§116 Configuration — confirm the established pattern, no new generic config subsystem.**
   `ClinicalNoteTemplate` (Phase 5) already demonstrates the intended shape (configurable,
   versioned, audited via the same domain-event mechanism every entity uses) for the one area that
   most needed it (clinical documentation structure). Building a fully generic runtime-configurable
   system for every item §116 lists (encounter types, alert thresholds, consent types, ...) would
   be unbounded scope with no concrete requirement driving it — named as a pattern to extend
   per-concern as real need arises, not built speculatively now.
5. **Final live smoke test** — boot the API, run one more real end-to-end walkthrough against a
   fresh patient exercising a representative cross-section (not all 28 categories redundantly, a
   final "the whole system is alive and coherent" confirmation), clean up, stop the API.
6. **Close out `PROGRESS.md`**: final phase-status table (all 22 phases DONE), final test counts,
   a closing summary of the whole build.

## 3. What does not get built (explicit gap summary — carried to whoever operates this system next)

| Item | Status | Why |
|---|---|---|
| Bulk historical-data migration tooling | Not done | No real legacy source system named anywhere in this build to migrate from |
| Generic runtime-configurable admin subsystem (§116's full list) | Not done | Unbounded scope, no concrete requirement; `ClinicalNoteTemplate` is the established pattern to extend per-concern |
| Documented downtime/read-only-summary procedure (§101) | Not done | A human/operational process, not application code |
| Database backup schedule, retention policy | Not done | Deployment/infrastructure decision, outside application code and outside this session's authority to decide for a real environment |
| CI/CD deployment pipeline | Not done | Same — infrastructure/ops decision, not EMR application code |
| TLS termination, secrets management, key rotation (spec §88) | Not done | Named already in Phase 19's blueprint; deployment-environment concerns, not application code |
