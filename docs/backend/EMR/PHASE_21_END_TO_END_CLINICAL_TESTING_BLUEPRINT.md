# Phase 21 — End-to-End Clinical Testing — Blueprint

Runbook heading: "Create realistic patient journeys. Test: Outpatient, Emergency, Inpatient,
Surgery, Follow-up, Chronic disease, Complex medical history." Per Decision #15, read the detailed
numbered spec sections: §111 (Automated Testing categories), §112 (Clinical Workflow Test
Scenarios — gives two concrete, detailed example journeys verbatim), §113 (Large Patient Test
Data).

## 1. What's already covered vs. what's genuinely new

Phases 10-14 each drove a real, live, multi-step HTTP walkthrough as part of finishing that phase
(10 outpatient, 11 inpatient, 12 emergency, 13 surgery/procedures, 14 follow-up/referrals) — each
proved its own phase's features work individually and end-to-end within roughly one encounter.
Phase 20 already produced real evidence at "large patient" scale (§113) — a 5-year, 60-encounter,
300-diagnosis patient — and found no performance problem. Re-running either of those isn't this
phase's job.

What's genuinely new, reading §111/§112 closely:

1. **§112's two example scenarios are journeys spanning *multiple encounters over time with a
   single evolving condition*** — not "prove each feature works," but "prove the *whole clinical
   narrative* is coherent and shows up correctly on one patient's timeline from first presentation
   to resolution/follow-up." No prior phase's walkthrough did this — each proved its own phase in
   isolation on a single or few-encounter patient, not a full multi-month clinical story combining
   anatomical findings → diagnosis evolution → orders/results → procedure → follow-up → resolution.
2. **§111's "Authorization Tests: ensure roles cannot access prohibited information"** — Phase 19's
   permission sweep confirmed every command/query *declares* `IRequirePermission`, but no phase has
   ever actually tested that a user *lacking* a permission is really denied at runtime — every live
   walkthrough this entire build has used the admin account, which has every permission. This is a
   real, unverified claim worth actually testing.
3. **§111's "Concurrency Tests: multiple clinicians editing"** — `RowVersion`/`IsConcurrencyToken()`
   is configured on every `AuditableEntity`, but no phase has ever actually triggered a real
   optimistic-concurrency conflict (two concurrent edits to the same row) to confirm the second one
   correctly fails rather than silently overwriting the first.

## 2. What gets executed (no new application code — this phase is testing, not building)

1. **Scenario 1 (§112 Example 1 — orthopedic/surgical journey)**: knee pain → anatomical finding
   (right knee) → suspected ACL injury (differential diagnosis) → MRI ordered → imaging result
   confirms tear → diagnosis updated to confirmed → surgery planned and documented (operative note)
   → rehabilitation follow-up encounter/referral → condition improves (diagnosis resolved) →
   timeline verified end-to-end.
2. **Scenario 2 (§112 Example 2 — chronic disease journey)**: cirrhosis diagnosed (chronic) →
   anatomical finding (liver) → lab monitoring across *multiple* encounters (showing a real trend,
   not one result) → ultrasound → medication adjusted (discontinue + new order, showing the
   adjustment) → hepatology consultation → follow-up trend documented → timeline verified
   end-to-end for longitudinal progress visibility.
3. **Authorization-denial test**: create a second, real, low-privilege user (one permission only),
   confirm a write action they're not permitted for returns 403 — not just that the admin account
   (all permissions) succeeds everywhere, which is all any prior phase has ever proven.
4. **Concurrency-conflict test**: fetch the same entity twice (two independent read snapshots),
   update and save the first (succeeds), then update and save the second using the now-stale
   snapshot (must fail with a real optimistic-concurrency conflict, not silently overwrite).

All against the live API and real Postgres, all synthetic data cleaned up afterward, matching this
build's established verification discipline for every phase so far.
