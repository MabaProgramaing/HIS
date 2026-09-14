# The pharmacy outbox row is written with the aggregate (HIS-059)

Companion to [`docs/backend/Inventory/OUTBOX-IN-TRANSACTION.md`](../Inventory/OUTBOX-IN-TRANSACTION.md)
(HIS-049), which explains the defect: an `OutboxMessage` added by a post-commit handler is saved
only if something else happens to call `SaveChanges` again in the same request. Pharmacy had the
same shape — fourteen `*ToOutboxHandler`s, each building its own envelope and handing it to
`IIntegrationEventPublisher` after the aggregate was saved. The rows most at risk were the ones
that matter most: `Pharmacy.DispenseLine.Charged.v1` (what Billing invoices),
`Pharmacy.DispenseLine.ChargeReversed.v1` (HIS-056) and the four alertable events (HIS-057).

## What is true now

- **One interceptor for every module.** `InventoryOutboxSavingChangesInterceptor` became
  `Persistence/Interceptors/OutboxSavingChangesInterceptor`. In `SavingChanges` it walks the pending
  domain events on tracked aggregates, asks each registered `IIntegrationEnvelopeSource` for an
  envelope, and adds the `OutboxMessage` row to the change tracker — so the row is in the same
  statement batch as the aggregate and commits or rolls back with it. Sources today:
  `InventoryEnvelopeSource` and `PharmacyEnvelopeSource`, registered as singletons in
  `Application/DependencyInjection.cs`. A module joins the path by adding a source; nothing else
  changes.
- **One staging store and one publisher.** `IOutboxStaging` / `OutboxStaging` (scoped, keyed by
  domain-event instance) and `IDomainEventOutboxPublisher` / `DomainEventOutboxPublisher` live in
  `Application/Common/Integration/OutboxStaging.cs`. Every `*ToOutboxHandler` in both modules is now
  one line: hand the event to the publisher. Staged → publish `IntegrationEventNotification`
  in-process, mark the row Published, save the mark. Not staged (an event raised outside a tracked
  aggregate, or a context built without the interceptor) → build the envelope from the same table
  and take the old `IIntegrationEventPublisher` path.
- **The envelopes have one home.** `Features/Pharmacy/Integration/PharmacyIntegrationEnvelopes.cs`
  holds the fourteen builders (`MappedEventTypes` exposes the list; a test asserts it equals the
  handler set). `PharmacyIntegrationEvents.cs` keeps the event-type constants and the one-line
  handlers.
- **Facility after the commit.** The four alertable events find their facility through
  PharmacyLocation → Warehouse — a query the interceptor must not run mid-save. Their envelopes
  carry a `FacilityResolver` instead of a value; `DomainEventOutboxPublisher` runs it on the same
  context after the commit, writes the answer onto the row (`OutboxMessage.AssignFacility`) and
  into the in-process notification, so the facility override in alert rules keeps working. A
  process that dies between commit and handler leaves the row with no facility: `OutboxDispatcher`
  still delivers it, group-wide. Delivered without a facility beats lost.

## What the tests hold

`tests/GreenLand.Application.Tests/Features/Pharmacy/PharmacyOutboxInSameTransactionTests.cs`,
wired like production (outbox interceptor → dispatch interceptor, MediatR to the real handlers):

- a finalized dispense's row is in the same `SaveChanges` batch as the dispense and ends Published;
- a recall follow-up's row is staged with the aggregate and carries the facility afterwards;
- a rolled-back transaction leaves no row;
- a second `SaveChanges` writes no second row;
- every pharmacy handler has an envelope in the table and vice versa (14).

The inventory suite (`InventoryOutboxInSameTransactionTests`) runs unchanged against the shared
types.

## Still on the post-commit path

Billing, EMR and HR outbox rows are still added by their handlers after the aggregate's save. Same
fix, one `IIntegrationEnvelopeSource` per module; on the owner's dashboard as separate tasks.
