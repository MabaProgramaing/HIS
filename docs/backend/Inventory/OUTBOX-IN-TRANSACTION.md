# The inventory outbox row is written with the aggregate (HIS-049)

## What was wrong

Every inventory domain event that maps to an integration event reached the outbox through a
post-commit-style handler: `DispatchDomainEventsInterceptor` publishes domain events in
`SavedChangesAsync`, and the matching `*ToOutboxHandler` then called
`IIntegrationEventPublisher.PublishAsync`, which **adds** an `OutboxMessage` to the change tracker
and delivers in-process. Nothing saved that row. `UnitOfWork.ExecuteInTransactionAsync` commits
without a final `SaveChanges`, so the row reached the database only if something else happened to
save again inside the same request:

- audited commands (185 of them): `AuditLoggingBehavior` writes its audit row with its own
  `SaveChangesAsync` after the handler, and the pending outbox row went along with it — by accident;
- commands whose in-process subscriber saved (an alert rule matched): the same accident;
- everything else — the system-dispatched sweeps (`SweepStockExpiryCommand`,
  `ExpireStaleReservationsCommand`), the RFID ingestion, any future unaudited write — **lost the
  event outright**. The business change committed; no `Inventory.*` row, no alert, no Billing
  posting, no `OutboxDispatcher` retry, because there was nothing to retry.

The task text framed it as "the row is created by a post-commit handler and can be lost on a
crash". The mechanism is different but the conclusion is the same, and worse: it did not need a
crash.

## What is true now

`OutboxSavingChangesInterceptor` (Persistence — named `InventoryOutboxSavingChangesInterceptor` until HIS-059 made it module-agnostic; registered before
`DispatchDomainEventsInterceptor`) runs in `SavingChanges`. For every pending domain event on a
tracked aggregate that `InventoryIntegrationEnvelopes` knows, it builds the envelope, adds the
`OutboxMessage` row to the change tracker — so the row is in **that** save's statement batch and
commits or rolls back with the business change — and records the (event, envelope, row) triple in
the request-scoped `IOutboxStaging` (`IInventoryOutboxStaging` before HIS-059).

After the save, the dispatch interceptor publishes the domain event as before and the
`*ToOutboxHandler` hands it to `IDomainEventOutboxPublisher` (`IInventoryIntegrationPublisher` before HIS-059):

- **staged** (the normal case): publish the `IntegrationEventNotification` in-process, mark the row
  `Published`, and save that mark (a nested save inside `SavedChangesAsync`, which the in-process
  subscribers already do). No second row.
- **not staged** (an event raised outside a tracked aggregate, or a context built without the
  interceptor): the old path — build the envelope here, hand it to `IIntegrationEventPublisher`.

The 46 envelope shapes moved out of the handler bodies into `InventoryIntegrationEnvelopes` —
one static function per event, and a table keyed by event type — so the interceptor and the
handlers cannot drift apart. The handlers are now one line each.

## Tests

`InventoryOutboxInSameTransactionTests` builds the context the way production does (both
interceptors in order, MediatR to the real handlers, SQLite) and proves:

- the outbox row goes to the database in the **same** `SaveChanges` as the purchase order (a
  counting interceptor records what each save sent);
- a rolled-back transaction leaves no row and no order;
- a later save does not write a second row (the post-commit handler marked the staged one);
- a context **without** the interceptor still gets a row the old way — the fallback holds;
- every `*ToOutboxHandler` in the inventory namespace has its envelope in the shared table, and
  vice versa.

`InventoryDomainEventToOutboxTests` (the envelope-shape tests) go through the fallback path and are
unchanged in what they assert.

## Out of scope, for the owner

Billing, EMR, HR and Pharmacy keep the post-commit path (`Features/Pharmacy/Integration/
PharmacyIntegrationEvents.cs` has the same five-handler shape). They have the same exposure:
their outbox rows are saved only if an audit or a subscriber saves after the handler. The same
interceptor with a per-module envelope table would close it; that is a task per module, not this
one.
