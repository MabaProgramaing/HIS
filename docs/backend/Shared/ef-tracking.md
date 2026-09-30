# EF change tracking: the child-insert defect

**Written for backend developers working in this codebase.** It explains one failure mode that has
been found and fixed here six separate times, why it keeps coming back, and what now stops it.

---

## The defect in one paragraph

Every entity in this domain assigns its own primary key in its factory method
(`Id { get; private set; } = Guid.CreateVersion7()`). EF Core decides the state of an entity it
discovers through a navigation by looking at whether the key is set: a set key means "this row
exists", so the entity is tracked as `Modified`, not `Added`. Hand a **new child** to a parent the
change tracker **already holds** and its INSERT goes out as an UPDATE of a row that was never
written.

What that looks like at runtime:

- **Zero rows affected**, which EF reports as `DbUpdateConcurrencyException` — blaming a collision
  that never happened, which is why this gets misdiagnosed as a locking problem. The child is lost.
- Or, where the id does collide with an existing row, **a quiet overwrite of somebody else's
  record**. No exception at all.

## Why it keeps coming back

The create path is correct and always has been. A parent that is itself `Added` cascades `Added` to
its whole graph, so `PurchaseOrder.Create(...)` plus `AddLine(...)` plus `Add(order)` is fine, and
that is the path every feature has a test for. Only the **second visit** to an aggregate is broken:
loading it and adding one more child. Those commands — "add a line to the notice that is already
there", "add a component to the kit" — are the ones that tend to ship without a test.

HIS-079 found the first instance when every kit refill was broken. HIS-091, HIS-095, the two kit
editors and HIS-103's neighbours each found another. HIS-104 swept the rest and made it loud.

## What to write

```csharp
var order = await dbContext.PurchaseOrders.Include(p => p.Lines).SingleAsync(p => p.Id == id, ct);

order.AddLine(itemId, quantity);
var line = order.Lines.Last();

// The order is already tracked and the line carries an Id assigned in the entity, so EF infers
// Modified: name the set to state that this is an insert.
dbContext.PurchaseOrderLines.Add(line);

await unitOfWork.SaveChangesAsync(ct);
```

`dbContext.<Set>.Add(child)` is safe unconditionally. On a parent that is itself new it is a no-op,
so there is no need to branch on whether the parent was loaded or created — and branching on that is
how the create path and the add path drift apart.

## What now stops it

### At runtime: `ChildInsertGuardInterceptor`

Registered **first** of the four save interceptors in
`Persistence/DependencyInjection.cs`. The other three all write to the change tracker — the audit
interceptor stamps `ModifiedAt`/`ModifiedBy` and rotates the concurrency token on every `Modified`
entry, the outbox interceptor stages integration rows from the events on them — so the guard runs
before any of that, sees the tracker exactly as the handler left it, and refuses a phantom row
before anything stamps it or announces it. It only reads the tracker, so it does not disturb the
ordering the other three depend on (HIS-049).

The evidence it needs is **"was this entity ever read from the database"**, and that is gone by the
time any interceptor runs: a `Modified` entry looks the same whether it was loaded and edited or
conjured out of a navigation. So the evidence is collected earlier, by `ChildInsertGuard`, which the
`ApplicationDbContext` constructor subscribes to `ChangeTracker.Tracked` — the one moment EF says
whether an entity came from a query.

An entity that enters tracking as an existing row without a query is a candidate. "Existing row"
means `Unchanged` **or** `Modified`, and both halves matter: replacing a collection the parent never
loaded tracks the child straight to `Modified`, while adding to a collection the parent *did* load
tracks it `Unchanged` and change detection flips it a moment later. `Added` and `Deleted` are never
inferred — somebody called `Add` or `Remove` and said what they meant.

Recording is not failing. A handler may hand the child to its parent and only then run the query
that triggers change detection, and fix the state afterwards — so the suspicion is banked and only
judged at `SavingChanges`, by which time `Add(child)` has moved the entry to `Added` and the
suspicion has answered itself.

**One ordering trap, because it cost an afternoon.** `ChangeTracker.Entries()` is what *runs* change
detection, and change detection is what tracks the child in the first place. So `Offenders` reads
the entries **before** asking whether there is anything to look at. An early `if (suspects.Count == 0)
return` in front of that call finds the set empty every single time and the guard sleeps through the
exact case it exists for.

### What is not the defect, and how the guard tells the difference

`BaseSpecification.AsNoTracking` defaults to **true**, so an aggregate read through a specification
comes back detached and `GenericRepository.Update` attaches it — root and existing children alike —
as `Modified`, none of it read by this context. Condemning that would condemn every ordinary update
in the codebase.

The distinguishing fact is the **parent**. The defect is a child handed to a parent *this context
loaded*, so an entry is refused only when it is the dependent end of a **collection navigation**
whose principal is tracked **and came from a query**. Under an attached root nothing is, so that
whole graph is taken at the developer's word. A plain reference — an order pointing at its supplier —
is not a parent/child relationship in this sense and is never considered.

`GenericRepository.Update` additionally names its root through `ChildInsertGuard.Allow(entity)`, so
the root itself is never a candidate; `_set.Update` there is the only EF attach point in the whole
`src` tree.

**One case is deliberately uncovered:** a genuinely new child added to a *detached* root and saved
through `Update`. EF marks it `Modified` exactly as it marks that root's existing children, and
nothing available at save time tells them apart. Those call sites — `AddBankStatementLineCommandHandler`
and its five siblings in Billing — already add the child to its own set by hand, with a comment
saying why. If you write a new one, do the same.

Owned types are excluded throughout. They share their owner's key and are written with the owner by
definition, so a `Modified` owned entry is never an insert pretending to be an update.

### In tests

Seeding a row, clearing the tracker, mutating the detached instance and calling `DbSet.Update(...)`
is a smell worth avoiding even though the guard no longer refuses it: put the entity in the state the
test wants **before** the insert, or reload it and mutate it tracked. `LoginCommandHandlerTests`,
`ListPurchaseOrdersQueryHandlerTests`, `SendContractForSignatureCommandHandlerTests` and
`CreateOffboardingCaseCommandHandlerTests` were all rewritten that way in HIS-104 — each got shorter.

### At build time: `EfChildInsertTrackingTests`

`EveryChildEntityInTheModel_CanBeAddedToItsOwnSet` walks the EF model, takes every non-owned entity
that is the dependent of a collection navigation, and asserts it has a `DbSet` on
`IApplicationDbContext`. The only fix available at a call site is `dbContext.<Set>.Add(child)`; a
child reachable only through its parent's navigation cannot be fixed at all. Following HIS-099's
concurrency-token sweep, this asks the model rather than keeping a list — a list is precisely how
fifteen tables were missed there.

## Where this is *not* the answer

Optimistic concurrency is a different failure with the same exception type. Tokens are HIS-099's
work and the parallel-load proof is HIS-128's; a `DbUpdateConcurrencyException` from a genuine
collision is two writers on one row, not an UPDATE of a row that was never written. If the guard did
not fire, it is the other one.
