# Inventory follow-up: §43 end-to-end scenario coverage

Written 2026-08-30, after the nine-phase spec-gap closure. Self-directed, per standing instruction.

## What the audit found

Spec §43 lists eighteen **mandatory end-to-end and edge-case test scenarios**. The audit checked
each against the test suite rather than assuming, and the finding is narrower than a naive name
search suggests.

The individual *behaviours* are well covered: FEFO selection, backorders, carton-to-base unit
conversion, minimum shelf life, quarantine and rejection, transfer discrepancy, disposal, contract
variance and stale approval outcomes all have tests. What is missing is the thing §43 actually asks
for — a test that walks the **whole chain** and proves the steps connect. A requisition test and a
goods-receipt test passing separately does not demonstrate that a requisition can become a purchase
order, be received in two deliveries, pass quality, and end up as available stock.

That distinction matters because the seams between features are where this module has actually
broken before: the projector that silently no-opped because no lot rows existed, and the EF
tracking bug where a child added to a field-backed collection was saved as a modification.

## Scope

Four scenarios, chosen because each crosses several features and none is provable by the tests that
exist:

1. **Complete Purchase** (§43) — requisition → approval → RFQ → quotation → PO → supplier
   confirmation → partial receipt → final receipt → quality acceptance → available stock. The
   longest chain in the module and the one most likely to have a broken seam.
2. **Rejected Quality** (§43) — receive, quarantine, reject part, prove the rejected quantity
   **never enters Available**, then return it to the supplier. The "never enters Available" claim is
   the one worth pinning: it is the difference between a quality process and a formality.
3. **Stock Count** (§43) — blind count → variance → recount → authorised adjustment → ledger
   reconciliation. Phase 4 made this possible; nothing yet proves it works end to end.
4. **Partial Department Fulfilment** (§43) — request exceeds availability, partial issue, backorder
   stays explicit, and later closes.

## Deliberately excluded, with the reason

- **Concurrent Last-Stock Issue** and **Reservation Race** cannot be proven by this suite. The
  fixture uses `NoOpInventoryConcurrencyLock`, and the real guard is a Postgres
  `pg_advisory_xact_lock`. I can prove the lock is acquired before the availability read, which is
  the correctness property in reach; I cannot prove two racing transactions serialise without a live
  Postgres. Writing a test that appears to cover these would be worse than leaving them uncovered,
  because it would retire the risk on paper without retiring it in fact.
- **Outbox Failure** already has a test (`OutboxAndInboxTests`).
- **Duplicate Message** is covered by the idempotency tests on the replayed-outcome commands.

## Verification

Each scenario ends green before the next begins: `dotnet build GreenLand.slnx -c Release` clean, and
the full suite passing. Baseline entering this work: **1510 domain + 1713 application**.

---

## Progress — all four done

Suite: **1510 domain + 1722 application**, all passing (from 1713).

**Complete Purchase.** Requisition → approval → RFQ → quotation → PO → two receipts → quality →
available stock, asserting at each seam rather than only at the end. The chain-of-custody assertions
are the point: the RFQ carries its requisition, the order carries both the requisition and the
quotation, and a partial delivery leaves the order open rather than settling it.

**Rejected Quality.** Receive → quarantine → part-reject → supplier return, with "never enters
Available" asserted at every step. This one **caught a modelling error in the test itself**:
`QuarantineIn` is classified inbound and carries the *source* status, paired with
`QuarantineRelease` carrying the target. Posting a `StatusChangeOut` alongside it double-counted,
which the projector reported as a balance of −500. The test now mirrors what `QuarantineFeature`
actually does.

**Stock Count.** Blind count → variance → recount that confirms the shortfall → authorised
adjustment → ledger reconciliation. The §23.2 rule that the correction goes through a controlled
adjustment rather than by editing a balance is asserted directly, as is the separation between
proposing and authorising.

**Partial Department Fulfilment.** A 100-unit request against 30 units of stock issues 30 and leaves
70 outstanding. This surfaced a real property of the domain worth recording: once a requisition is
dispatched it is closed to further issuing, and confirming receipt does **not** absorb the
outstanding quantity. The backorder survives the handover, and the remainder is filled by a fresh
requisition. Both facts are now pinned by tests.

### Still not covered, and why

**Concurrent Last-Stock Issue** and **Reservation Race** remain unproven, as planned. The fixture
uses `NoOpInventoryConcurrencyLock` and the real guard is a Postgres `pg_advisory_xact_lock`. A test
here would demonstrate the lock is *called*, not that two racing transactions serialise — and
retiring that risk on paper is worse than leaving it visible.
