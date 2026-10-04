# Changelog

One entry per task, newest first. Each names what a user can now do, the files that changed, any
migration, and how it was verified. Commit URLs are in `.control/LOG.md` (untracked) and on the branch.

## HIS-243 · The deploy's baseline links derive their target from the script that owns it, instead of carrying a second copy that can be wrong · 2026-09-26

**Production was down, deterministically, on every restart, because of two string literals.** The deploy carries a
database at any point in the migration history onto the current baseline through five links, each of which asks
*"has this database already reached baseline N?"* before running that baseline's adopt script. The five target ids
were written out by hand in `deploy.yml`, and two of them were wrong:

| link | its adopt script inserts | the target the deploy passed | |
|---|---|---|---|
| 1 | `20260920173243_Baseline` | `20260920173243_Baseline` | ✅ |
| 2 | `20260922012142_Baseline2` | `20260922012142_Baseline2` | ✅ |
| 3 | `20260922175616_Baseline3` | `20260922175616_Baseline3` | ✅ |
| 4 | `20260923204326_Baseline4` | `20260922175616_Baseline4` | ❌ |
| 5 | `20260925083141_Baseline5` | `20260922175616_Baseline5` | ❌ |

**Links 4 and 5 reuse Baseline3's timestamp with only the trailing name edited** — the signature of a copied line.
Every production database was long past `20260922175616`, so `reached()` answered true, both links printed
`SKIP: already at or past`, and neither adopt script ran. `MIGRATIONS APPLIED: none (the database was already
current)`, and it was not: the `20260925083141_Baseline5` history row was never inserted.

The API migrates on boot. It found that migration pending, ran it against a schema that already had every table,
and died on `42P07: relation "Accounts" already exists`. `/health/ready` therefore never answered, and nginx
returned **502 on `/api/v1/auth/login`** to a real user.

### The target now has exactly one home

Every id was already written down once, correctly, inside its own adopt script — as the `baseline` constant that
script INSERTs into `__EFMigrationsHistory`. `deploy.yml` no longer repeats it; each link extracts it from the
script it is about to run, so the comparison and the insertion cannot disagree.

**The extraction is anchored on that declaration, and deliberately not on "the only id in the file" or "the last
one".** Every adopt script also names the id it *retires* — the bound of its `DELETE` — so those rules would find
two candidates or pick the wrong one. **Zero or many is a hard failure, because an empty target would be worse
than a wrong one:** `reached()` would compare against `''`, which every row satisfies, and *every* link would be
skipped silently.

### What is now impossible rather than merely fixed

`WorkflowRunnerGuardTests` gains five assertions, all derived from the files rather than listed:

- every link compares against the id its own adopt script inserts;
- the **last** link's target equals the newest `*_Baseline*` migration still in the repository — which is exactly
  the migration `Migrate()` finds pending when its row is missing, so this is the production failure stated as one
  comparison;
- no *executable* line of `deploy.yml` carries a baseline id as a literal (comments are exempt: they are a dated
  account of the incident, and nothing a comment says can skip a link);
- every adopt script declares exactly one non-empty inserted id, and also names the id it retires — which is what
  makes the anchor necessary rather than convenient;
- every adopt script on disk is run by exactly one link, so a sixth squash that adds its script and forgets its
  line fails here instead of on the next deploy.

### A merge had to come first, and that was the sharpest hazard in the task

`main` and `inventory` had diverged on this one file. The guarded `run_link`/`reached()` structure was written by
the owner **directly on `main`** (`d2908c97`, *"Fix deploy pipeline crash-looping on every deploy after a baseline
squash"*), and `inventory` still had the older unguarded form — ten unconditional `apply` calls and no `reached()`
at all. **Editing `deploy.yml` on `inventory` without merging first would have deleted the owner's guard at the
next merge and restored the crash-loop it was written to prevent.** `main` was merged in first (a fast-forward to
`2aae27f5`, so there is no merge commit), and every change here is on top of the owner's structure.

### This does not repair production

The running database still lacks its `20260925083141_Baseline5` row. Nothing here reaches it: the fix takes effect
when a deploy runs with it, or when somebody applies `adopt-baseline-5.sql` by hand. **No deploy was triggered and
no database was touched from here** — that is the owner's to run and observe.

### Files

- `.github/workflows/deploy.yml` — `baseline_target()`, a `run_link` that derives its own target and refuses the
  wrong number of scripts, and the five call sites with their literals removed
- `backend/tests/…/Common/WorkflowRunnerGuardTests.cs` — **5 new tests** (the file already read these workflows)

**No migration. No production code changed** — the defect was in the deploy workflow and the guard that should
have read it.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors, 0 warnings), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~WorkflowRunnerGuard"`:
**9 passed, 0 failed, 0 skipped** against a measured baseline of **4**. The five new tests are the whole delta.

**Seen red first against the real defect**, before anything was changed:

```
deploy.yml:219 compares against 20260922175616_Baseline4, but deploy/adopt-baseline-4.sql inserts 20260923204326_Baseline4.
deploy.yml:224 compares against 20260922175616_Baseline5, but deploy/adopt-baseline-5.sql inserts 20260925083141_Baseline5.
```

and, as one comparison:

```
Expected: "20260925083141_Baseline5"
Actual:   "20260922175616_Baseline5"
```

Then checked by three mutations against the *new* derived form, each reverted: pointing link 5 at link 4's adopt
script, emptying an adopt script's declaration, and deleting link 5 outright — caught, named and reverted in turn.
**No database, no server, no deploy.**

## HIS-241 · The credential-compliance percentage is decided against the clock, not against a stored verdict · 2026-09-25

**`CredentialVerificationStatus.Expired` is a human opinion, not a fact about the date.** It is reachable from
exactly one place — `MarkCredentialExpiredCommand`, called from `CredentialsController` — and no job, schedule or
domain event sets it (`CredentialExpiryNotificationJob` only notifies). So a licence that lapsed last month is
still `Verified` until somebody presses a button.

`DashboardMetrics.ComputeCredentialComplianceAsync` counted `Status == Verified` with **no date comparison
anywhere in the method** — it did not even take an `IDateTimeProvider`. **The figure an HR manager reads was
optimistic by exactly the number of credentials that had lapsed since the last time anybody pressed that button,
and drifted further the longer nobody did: least accurate precisely when it mattered most.** Eleven lines below
in the same class, `ComputeLicenseExpirationCountAsync` has taken an `IDateTimeProvider` and compared dates all
along, and nothing told a reader which of the two figures was which.

### Nothing unsafe was ever permitted, and that is why this is sized as a measurement fix

Every path that **gates** a decision already re-decided against the clock, and **all four are untouched**:
`GetEmployeeCredentialComplianceQueryHandler`, `ListEligibleForDepartmentQueryHandler`,
`RosterConflictDetector`'s **blocking** branch (which delegates to the first of those), and
`PharmacyCredentialRules.LicencePermits`. A lapsed mandatory credential **did** block a roster publish before
this change and still does.

### What "compliant" now means, and why it is the gate's definition

`(Verified or Expiring)` **and** `(ExpiryDate is null || ExpiryDate >= today)` — character for character what
`GetEmployeeCredentialComplianceQueryHandler` means by a valid credential. Counting only `Verified` was a
**second** inconsistency in the other direction: a dashboard that called a nurse uncertified while the roster let
her work.

⚠ **The `Expiring` arm is inert today, and that is worth saying rather than implying an effect.** Twelve places
read that status; **nothing writes it.** There is no `MarkExpiring` on `Credential`, no job and no event — so no
row can currently hold it. It is included for agreement with the gate, not for a change in the number. The test
that covers it has to set the status through EF's change tracker for exactly that reason.

The DTO field `VerifiedCredentials` is now `CompliantCredentials`, because that is what it counts. No caller read
it — all three dashboards use `CompliancePercent` only — so nothing outside the Application layer moves.

### The roster's informational branch listed only what somebody had already noticed

`RosterConflictDetector`'s **informational** branch listed *other* (non-mandatory) credentials whose `Status` was
`Expired | Suspended | Revoked` and never compared `ExpiryDate`. So it reported the credentials somebody had
already pressed the button about and **stayed silent about the ones nobody had** — the same defect, in the place
best positioned to prompt the fix. It now also lists a credential whose expiry has passed, and says which of the
two it is:

> *"Employee's credential 'LIC-…' expired on 2026-08-26 and is still recorded as Verified."*

That second half is HR's cue to mark it expired, which is the only way that status ever changes.

**The comment above that branch was read first, as it deserved to be.** It excludes categories already reported
by the blocking branch *"to avoid a contradictory Blocking+Information pair for the same underlying gap"* — and
that exclusion is **by category, across every required category of the employee**, so widening the query by date
cannot reintroduce the pair: a date-lapsed *mandatory* credential is still skipped there and still reported once,
as Blocking. **A test asserts exactly that**, because it is the one thing a careless widening would have broken.

### Out of scope, and left deliberately

**Whether a recurring job should set `Expired` automatically.** Both answers are defensible — an automatic flip
makes the status trustworthy everywhere, but it overwrites a human-curated field and would fire on credentials
whose renewal is already in flight. That is an owner decision, and neither fix here depends on it.

### Files

- `…/Features/Hr/Dashboards/DashboardMetrics.cs` — the date test, the `IDateTimeProvider`, the renamed field
- the three dashboard handlers (Executive HR, Clinical Workforce, Compliance) — each passes the provider it
  already injected
- `…/Features/Hr/Rostering/RosterConflictDetector.cs` — the informational branch
- `backend/tests/…/Dashboards/CredentialComplianceClockTests.cs` (new, **5 tests**)
- `backend/tests/…/Rostering/RosterConflictDetectorTests.cs` — **2 tests** and a helper the existing one could
  not express (it hardcodes a 2030 expiry, which is why nothing covered this)

**No migration.**

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~Credential|FullyQualifiedName~Dashboard|FullyQualifiedName~RosterConflict"`:
**111 passed, 0 failed, 0 skipped** (Domain 2, API 24, Application 85) against a measured baseline of **104**.

**Seen red first on the roster half**, against unchanged source:
`DetectAsync_CredentialLapsedByDateWhileStillSayingVerified_RaisesTheInformationalConflict` →
`Assert.Single() Failure: The collection was empty` — the lapsed credential produced no conflict at all. The
mandatory-credential test passed before **and** after, which is the evidence that the blocking path was already
correct.

**The dashboard half was checked by mutation** (the date test removed, signature kept, since the new signature
cannot compile against the old one): `Expected: 1, Actual: 2` — the licence that lapsed a month ago counted as
compliant.

## HIS-242 · CI had produced no verdict all day, and the log the owner sent contains no build error · 2026-09-25

Run **218** (job *"Images · api + frontend build as the deploy does"*, commit `148d4973`) ends in
`##[error]The operation was canceled.` — and that is the only `##[error]` in 1,300 lines. **The API image built
cleanly**: `#20 Exit status: 0`, image exported and imported. `timeout-minutes: 45` is not implicated either; the
job died at **8 minutes**. Nothing in the C# is wrong and HIS-240's Postgres work is not involved — `images`
carries `needs: [backend, frontend]`, so both had already passed for that commit.

**What killed it was arithmetic.** One self-hosted box runs jobs serially:

| | measured from the owner's log |
|---|---|
| `backend` + `frontend` before `images` could start | **~33 min** (14:36Z push → 15:09:01Z) |
| API image | **6m57s**, of which `dotnet publish` **296.8 s** and a **46 s** pull of the 189.60 MB SDK layer |
| frontend image | killed **60 s into `npm ci`** |
| a full run | **≈48 min** |
| interval between the day's 14 pushes | 3, 35, 25, 24, 29, 36, 16, 17, 13, 13, 22, 18, 40 — **median ≈ 22 min** |

`cancel-in-progress: true` is correct: a superseded run should die. **The defect is that no run fits inside one
commit interval**, so every run was cancelled by the next push and the counter reached 218 with no verdict
produced at all.

### The comment claimed a cache the configuration destroyed

`ci.yml` said, immediately above `setup-buildx-action`: *"The box's daemon builds these; its layer cache persists
between runs."* **It does not.** `docker/setup-buildx-action@v3` with no `driver:` creates a throwaway
`docker-container` builder per job, and the log shows both ends of its life —
`buildx create --name builder-e45d3cb4-… --driver docker-container` at **15:09:13** and `buildx rm` at
**15:17:07**. BuildKit's cache lives *inside* that container, there is no `cache-from`/`cache-to` to carry it
out, and the log shows the bill three times: the SDK layer pulled in full, `dotnet restore` in full,
`dotnet publish` in full.

Now `driver: docker`, which really does build on the box's daemon and reuse its persistent layer cache — **and
which is also how `deploy.yml` builds these same two images** (plain `docker build`, no buildx at all, lines
56–57). So a job whose name is *"as the deploy does"* now actually matches the path it exists to check. Nothing
here needs `docker-container`: no `platforms:` key anywhere in the file, and no cache export. Both build steps
also say `provenance: false` outright, because the docker driver has no exporter that can attach attestations
and relying on the action to infer that from the driver is how the frontend step would have broken instead.

### `images` is no longer a per-commit gate

```yaml
if: github.ref == 'refs/heads/main' || github.event_name == 'pull_request' || github.event_name == 'workflow_dispatch'
```

**What a push to `inventory` checks afterwards:** the Release build of the whole backend solution with the Domain
and Inventory test suites against a real Postgres service container, plus lint/test/build of the two
inventory-facing frontend projects. **What it no longer checks:** that the two Docker images still build, and
that the API image refuses to start without configuration. Those run on `main`, on a pull request and on
`workflow_dispatch`. This is a **policy default the owner can overrule.**

⚠ **The `pull_request` arm is inert today**, because this workflow has no `pull_request:` trigger — and adding
one would be actively harmful here: a push to a PR branch would start **two** runs on one serial box, which is
the opposite of the point. It is written for the day a `pull_request:` trigger is added deliberately.

### Honest about what this does not fix

Removing `images` takes a feature-branch run from **≈48 min to ≈33** (estimate — only a real run can confirm it,
and this change does not claim to have proved anything about one). **33 is still above the ~22-minute median, so
cancellation is reduced, not eliminated.** The remaining 33 minutes is `backend` + `frontend`, which neither half
of this task touches — the backend job compiles with `dotnet`, not Docker, so the layer cache does nothing for
it. A second caveat on the cache: `deploy.yml` runs `docker builder prune -f` at the start of every deploy, so
the first `images` build after a deploy to `main` still pays full price.

The four `-maxcpucount:1 -p:UseSharedCompilation=false -p:BuildInParallel=false --disable-build-servers` flags
are **untouched**. The log shows 273 % CPU on 8 cores, 15.11 GiB total memory and 33 containers already running;
those read as a deliberate memory-pressure mitigation, and relaxing them is a separate decision.

### Files

- `.github/workflows/ci.yml` — the driver, the two `provenance: false` lines, the job condition, and three
  comments that now match the configuration
- `backend/tests/…/Common/WorkflowRunnerGuardBuildCacheTests.cs` (new, **2 tests**)

**No migration, no C# behaviour change.**

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~WorkflowRunnerGuard"`: **4 passed, 0 failed, 0
skipped**, against a measured baseline of **2**. `EveryJob_RunsOnTheSelfHostedRunner` stays green.

**Seen red first, against the pre-change file** (restored with `git checkout HEAD --`, then put back):

```
EveryBuildxSetup_ChoosesItsDriver_BecauseTheDefaultThrowsTheCacheAway  → Offending steps: ci.yml:319
TheImagesJob_IsNotAPerCommitGate  → Assert.Contains() Failure  String: "if: always()"
```

That second failure line is worth keeping: the first version of the guard read the *last* `if:` in the job block
and found the cleanup step's `if: always()`, which would have failed a correctly configured job. It now reads
job-level indentation only, and asserts the condition names `refs/heads/main` and `workflow_dispatch` rather
than merely existing — an always-true `if:` would otherwise pass while putting the 15-minute job back on every
push.

**No CI run is treated as the verification.** The next real run is the owner's to observe.

## HIS-239 · Two people creating the same numbering sequence at once no longer both succeed · 2026-09-25

`NumberingSequenceConfiguration` said a unique index **"cannot enforce"** one-active-sequence-per-type, because
Postgres treats NULL `FacilityId` values as distinct. `CreateNumberingSequenceCommandHandler` repeated the claim
and cited that file; the file cited the handler's shape. **So the wrong conclusion was written twice and each
copy pointed at the other as its authority** — and `BudgetLineConfiguration`, four files away, states the same
subtlety and solves it with a pair of filtered unique indexes.

The premise is true. The conclusion does not follow.

### What it cost, which is not tidy data

`NumberingSequenceResolver` resolves with `FirstOrDefaultAsync`. With two rows present, the number a new
**employee**, **requisition** or **payroll bank batch** receives depends on which row Postgres happened to
return — and each row then advances **its own** `NextValue`, so the same number goes out twice and lands on
`Employee.EmployeeNumber`, `RecruitmentRequisition.RequisitionNumber` or `PayrollBankBatch.BatchNumber`, each of
which carries its own unique index. A read-decide-write with no constraint underneath cannot see a second
caller between its read and its write.

### The index, and the two preconditions MEASURED rather than assumed

```
CREATE UNIQUE INDEX "IX_NumberingSequences_SequenceType_FacilityId" ON hr."NumberingSequences"
    USING btree ("SequenceType", "FacilityId") NULLS NOT DISTINCT WHERE ("IsDeleted" = false)
```

Read back out of `pg_indexes` by the test, not quoted from the source. **PostgreSQL 18.6** (`docker-compose.yml`
and `ci.yml` both pin `postgres:18`) and **Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3.0**, which does emit
`AreNullsDistinct(false)` as real DDL. Another product compiling that call would have proved nothing about this
build, so `NumberingSequenceUniquenessTests` asserts both and will say so if either stops holding. The
`BudgetLineConfiguration` pair remains the fallback for an estate that cannot assume 15+.

**Filtered on `IsDeleted`, and that is a decision rather than a copied habit.** Every `AuditableEntity` carries a
global soft-delete query filter, so the handler's pre-check cannot see a retired row. An unfiltered unique index
can — and the two would then disagree about which rows exist: the handler would allow the create and the
database would refuse it, so a retired sequence could never be replaced. 152 of this estate's 275 unique indexes
already pair `IsUnique` with this filter.

**It replaces the plain `(SequenceType, FacilityId)` index rather than joining it, and that was measured too.** A
partial index only serves a query whose predicate Postgres can prove implies the filter, and EF emits
`NOT "IsDeleted"` where the index says `"IsDeleted" = false`. With sequential scans off, the resolver's own query
plans as `Index Scan using "IX_NumberingSequences_SequenceType_FacilityId"`, with only `IsActive` left as a
filter — so no second non-unique index is needed.

### The pre-check stays, and the race now answers the same way

The handler's pre-check is kept: it answers the ordinary case with a sentence naming company-wide versus
facility, before any write is attempted. A unique-violation catch now answers the case it cannot see, returning
the **same** `NumberingSequence.AlreadyExists` rather than `GlobalExceptionHandler`'s generic 409
`Record.DuplicateValue`. Both refusals build their message in one place, so they cannot drift.

### The duplicate count, and the deploy path

**Zero duplicate groups on every database reachable from here**, and the only production writer is this one
handler (the seeder adds a missing type and nothing else). A deployed database that once lost the race would
still fail `CREATE UNIQUE INDEX` and take the deployment with it, so the migration merges first: for each
`(SequenceType, FacilityId)` group it keeps the row with the **highest `NextValue`** — the high-water mark of
numbers already issued, since keeping a lower one would re-issue numbers that already exist — and soft-deletes
the rest with `DeletedBy = 'HIS-239 duplicate merge'`. `PARTITION BY` groups the NULLs together, which is the
exact inverse of the index's NULL rule and the reason both are commented.

The statement is one constant so the migration and its test cannot drift. The test **drops the index, plants
three duplicates, runs that exact statement, and re-creates the index** — the only way to prove the deploy works
on a database that has the problem, because once the index exists duplicates can no longer be created to test
with.

### Files

- `…/Configurations/Hr/NumberingSequenceConfiguration.cs` — the index, and the corrected note
- `…/Features/Hr/NumberingSequences/…/CreateNumberingSequenceCommandHandler.cs` — the catch, and its corrected note
- `…/Migrations/NumberingSequenceDuplicateMerge.cs` (new) — the merge statement, shared with its test
- `…/Migrations/20260925155945_NumberingSequenceUniqueness.cs` (+ Designer, snapshot) — **one migration**
- `backend/tests/…/Features/Hr/NumberingSequences/NumberingSequenceUniquenessTests.cs` (new, **7 tests**)

**One migration.** The folder is now 247,476 lines across 8 files — 49.5 % of the 500,000 at which the standing
rule says to squash again, roughly five migrations away.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~NumberingSequence|FullyQualifiedName~Budget|FullyQualifiedName~MigrationBaseline"`:
**68 passed, 0 failed, 0 skipped** (Domain 20, Application 48) against a baseline of **61**. `Skipped: 0` is the
evidence that the PostgreSQL-backed tests ran rather than quietly opting out — including
`MigrationBaselineTests`, which applies the whole chain from zero, so the new migration is proven as SQL and not
only as a model.

**Seen red first:** `TwoRacingCreates_LeaveOneCompanyWideSequence_AndTheLoserIsToldWhy` failed with
**`Expected: 1, Actual: 2`** — two company-wide `EmployeeNumber` sequences, both committed, nothing reporting it
— and the DDL assertions failed against a table whose index list had no `NULLS NOT DISTINCT` in it.

Every test here needs a real server, and that is not laziness: SQLite treats NULLs as distinct in a unique index
with no way to say otherwise, so a SQLite-backed test would insert the duplicate happily and **assert the defect
instead of the fix**.

## HIS-238 · A blank text field is a 400 with the reason, not a 500 saying "An unexpected error occurred." · 2026-09-25

`AmendDischargeSummaryCommand` had no validator, so a blank amendment reached `DischargeSummary.Amend`, which
throws `ArgumentException("Amendment text is required.")`. Its handler catches `InvalidOperationException` **and
nothing else**, so the throw arrived at `GlobalExceptionHandler` — which mapped two EF exceptions and nothing
else — and became **500, "An unexpected error occurred.", no detail**, logged as *"Unhandled exception on
{Path}"*. **A user typing nothing was recorded as a server fault, on an amendment to a discharge summary.**

That handler's catch is the evidence rather than the bug: somebody stood at that line, reasoned about domain
exceptions, and covered the arm a validator would *not* have covered while leaving the two a validator *would*.
That is what distinguishes *not noticed* from *judged unnecessary*.

### One arm covers 2,180 throws; the validators cover one command each

`GlobalExceptionHandler` now maps `ArgumentException` to **400 with the guard's own message**. The domain holds
**1,993 `throw new ArgumentException`** (667 guarding `IsNullOrWhiteSpace`) and **187
`ArgumentOutOfRangeException`**, and every reachable one of them was a 500.

**`ArgumentNullException` is deliberately excluded, and the exclusion is measured rather than cautious:** the
domain throws it **zero** times, while `ArgumentNullException.ThrowIfNull` appears **44** times across `src`
guarding injected dependencies and internal invariants. **Those are our bugs, not the caller's** — a 400 would
tell somebody to fix their request when the fault is ours. Its sibling `ArgumentOutOfRangeException` stays
**in**: a quantity out of range is the caller getting it wrong, exactly like a blank string.

**The message is surfaced.** These are developer-written guard sentences (*"Amendment text is required."*), and
the handlers that catch `InvalidOperationException` already surface theirs the same way. A 400 with no detail
would tell a caller they got something wrong without saying what, which is most of the value of the change. The
500 keeps **no** `Detail`, because an arbitrary exception's message is the one place an internal string could
reach a caller.

### The logging was half the defect, and it is fixed too

The mapper logged **every** exception at `Error` as *"Unhandled exception on {Path}"*. So the fix would have
left a user's blank field filling an error dashboard as a server fault. A 4xx is now a `Warning` naming the
status, path and title; the 500 keeps `LogError` **and** the stack trace, because that one is ours.

### The population guard, and its list is CLOSED

`ValidationBehavior` takes an `IEnumerable<IValidator<TRequest>>` and runs what it is given — **an empty
collection is a pass.** Nothing is mis-wired; `AddValidatorsFromAssembly` registers all **793** validators that
exist. "Validated" was a property of whether somebody remembered.

Measured **by reflection**, which diverges from the block's grep-derived figures and is reported as measured:

| | block (source grep) | measured (reflection) |
|---|---|---|
| `ICommand<>` implementations | 1,138 | **1,153** |
| with no registered validator | 507 | **509** |
| of those, declaring a `string` | 127 | **124** |
| registered validators | 786 | **793** |

**And the gap splits into two kinds that the single figure hid.** Of the 124: **41 declare a REQUIRED
(non-nullable) string** — the traced defect's exact shape, where a blank reaches a guard written to refuse it —
and **83 declare only OPTIONAL strings**, where a blank is legitimate by design and `NotEmpty` is not the
missing check. Only about a third of the number is the defect it was reported as.

**The known-gap list is a closed literal of those 124 names, split by kind.** That is the mechanism: a command
added tomorrow is **not** on it and fails the test. Three tests defend it — a new offender fails, a stale entry
must be deleted (so the number can only fall), and floors under the reflection queries so a query that stopped
matching cannot pass everything below it.

### The traced command's validator, with bounds chosen rather than copied

`AmendDischargeSummaryCommandValidator`: `NotEmpty` on both fields, `MaximumLength(4000)` on the amendment and
`1000` on the reason. **Sixteen of `DischargeSummary`'s string properties carry a `HasMaxLength` and
`Amendments` is the one that does not** — while being the only one that *grows*, since `Amend` appends each
entry to the previous. So this bounds each **increment**, not the column: 4000 matches the narrative tier its
siblings use (`KeyFindings`, `ProceduresSummary`), 1000 the short-justification tier (`AdmissionReason`,
`Diet`). **The unbounded column is a migration and is left as a follow-up** — bounding an accumulator is a
different decision from bounding what a caller may add to it.

### Files

- `…/GreenLand.API/Middleware/GlobalExceptionHandler.cs` — the arm, and the levelled logging
- `…/Emr/DischargeSummaries/Commands/DischargeSummaryCommandValidators.cs` — the traced validator
- `backend/tests/GreenLand.API.Tests/Middleware/GlobalExceptionHandlerTests.cs` (new, **7 tests** — the mapper's first)
- `backend/tests/GreenLand.Application.Tests/Common/Behaviors/CommandValidatorCoverageTests.cs` (new, **4 tests**)

**No migration.** The 759 `InvalidOperationException` throws are untouched, as the block required: mapping
state-machine violations is a second decision with a different answer per call site.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~Validator|FullyQualifiedName~DischargeSummary|FullyQualifiedName~ExceptionHandler|FullyQualifiedName~Concurrency"`:
**137 passed, 0 failed, 0 skipped** (API 7, Application 130) against a baseline of **126** (Application only —
`~ExceptionHandler` matched **zero** before this task, forward-looking by design, and matches seven now).

**Seen red first on the traced path**: with the arm reverted, `ADomainGuardClause_IsA400CarryingItsOwnMessage`
fails with **`Expected: 400, Actual: 500`**, and so does the out-of-range case. The five that pass either way
are the ones that must not regress — both 409 arms, the 500 last resort with no `Detail`, the
`ArgumentNullException` exclusion, and the traceId.

## HIS-237 · `ISelfScopedRequest` now has a guard over the promise that exempts 37 requests from the permission pipeline · 2026-09-25

`ISelfScopedRequest` has exactly **one** consumer in the solution — `PermissionCoverageTests` — and that
consumer uses it only to **skip** the request when checking that every request declares a permission. So the
marker's effect is entirely **subtractive**: it removes its implementors from the one guard that would otherwise
ask anything of them, and in exchange its own summary promises each one *"either runs before there is a caller
to check … or it acts only on the caller's own rows, resolved from the ambient identity and never from a
parameter."* **Nothing checked that** — the declared-but-unenforced shape, on the interface that decides which
requests skip the permission pipeline.

### The population has drifted twice in one day, which is the argument for the guard

| when | reported | actual |
|---|---|---|
| the candidate that banked this | **26** | — |
| the block, 07:24Z | 35 | 35 |
| taken, 14:20Z | — | **37** |

The first miscount was four types declaring the marker on a **continuation line**, which a declaration-line
census loses. The second drift was **+2 in two and a half hours**, from an ordinary feature task — **and both
of those two are mine**: HIS-230 added `GetMyPreferredLanguageQuery` (declaration line) and
`SetMyPreferredLanguageCommand` (continuation line). A hand-kept count of this population is not merely
fragile; it went stale while the task to fix it was queued.

So the guard **asserts no literal count.** It derives the population by reflection, reports what it found, and
asserts only that the result is non-empty and that every continuation-line implementor is present by name.

### What the guard enforces — and what it explicitly does not

**Enforced (reflection can see it):** no implementor declares a parameter that could carry a subject. The
predicate flags **anything ending in `Id`**, deliberately broader than a list of known subject names — a list of
`UserId`/`EmployeeId`/`PatientId` would pass today and would *still* pass if somebody added `OwnerId` or
`TargetUserId` tomorrow, which is the realistic violation.

**Not enforced, and said so in the failure message and the doc comment:** that a handler resolves its resource
*through* the caller's rows. That lives in a handler body. **A green run is not the whole promise**, and the
message says so, so nobody reads it as more than it is.

### The five resource-id exceptions, each justified by the line that scopes it

An `Id` that names a **resource** is legitimate; the handler must scope the lookup. Verified by reading each
handler rather than trusting the convention:

| request | parameter | the line that scopes it |
|---|---|---|
| `DeletePasskeyCommand` | `Id` | `DeletePasskeyCommandHandler:20` — refuses when `credential.AppUserId != userId` |
| `DeleteReportFilterCommand` | `Id` | `DeleteReportFilterCommandHandler:266` — `f.UserId == userId` in the query |
| `MarkNotificationReadCommand` | `Id` | `MarkNotificationReadCommandHandler:193` — `n.RecipientId == userId` in the query |
| `RevokeSessionCommand` | `SessionId` | `RevokeSessionCommandHandler:20` — refuses when `session.AppUserId != userId` |
| `MarkSessionCompromisedCommand` | `SessionId` | `MarkSessionCompromisedCommandHandler:21` — same shape |

**This is an exception list, not a population** — the shape HIS-232 established: derive the population,
hand-keep only the exceptions, make each carry a reason the suite enforces, and put a floor under the
derivation. A test refuses an exception whose reason is too short to be one.

### Behavioural coverage: two already existed, one did not

The exceptions are the only implementors that accept an id, so they are the only ones where "the handler scopes
it" is load-bearing — the half the structural guard cannot see.

**Already covered, named rather than duplicated:**
- `RevokeSession_OwnedByAnotherUser_ReturnsNotFoundAndDoesNotRevoke`
- `MarkSessionCompromised_OwnedByAnotherUser_ReturnsNotFound`
- `MarkRead_OnSomeoneElsesNotification_IsNotFound`
- `SavedFilters_ArePerUserAndReport_AndANameSavedAgainReplaces`

**Not covered at all: `DeletePasskeyCommand`.** No test in the solution constructed
`DeletePasskeyCommandHandler` — the existing passkey tests cover ceremony payload shapes. **Three tests added**:
another user's passkey is not found and is not deleted, the caller's own is deleted, and a non-existent id gives
the identical `Passkey.NotFound` — because an unknown id and somebody else's id must be indistinguishable, or
the difference tells a caller which ids are real.

### Files

- `backend/tests/GreenLand.Application.Tests/Common/Messaging/SelfScopedRequestGuardTests.cs` (new, **4 tests**)
- `backend/tests/GreenLand.Application.Tests/Features/Shared/WebAuthn/DeletePasskeyCommandHandlerTests.cs`
  (new, **3 tests**)

**No production code changed and no migration** — which requests carry the marker is out of scope, and nothing
violates the rule today.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~PermissionCoverage|FullyQualifiedName~SelfScoped|FullyQualifiedName~Session|FullyQualifiedName~Passkey|FullyQualifiedName~Notification"`:
**91 passed, 0 failed, 0 skipped** (Domain 25, Application 66) against a baseline of **84**. The seven new tests
are the whole delta. **`~SelfScoped` matched zero before this task** — forward-looking by design, as the
controller noted — and matches four after.

**The guard starts green, and that is stated rather than hidden.** To show it has teeth, a throwaway
`His237ProbeQuery(Guid TargetUserId)` carrying the marker was added to the Application assembly — the assembly
the guard actually scans, so a fixture type in the test assembly would have proved nothing — and the guard
failed naming it:

> *These `ISelfScopedRequest` implementors take an id parameter that is not a known caller-scoped resource …
> `His237ProbeQuery.TargetUserId`. NOTE: this test cannot see whether a handler actually scopes its lookup —
> that half of the promise is a reading obligation, not something reflection can check.*

The probe was removed and the suite returned to green. No database.

## HIS-236 · The idempotency key now includes the caller, so two users sharing an `Idempotency-Key` no longer share one response · 2026-09-25

`IdempotentAttribute` built its cache key as `idempotency:{path}:{header}` — **no caller identity anywhere** —
and `CacheService` adds none of its own (*"keys are stored as-is"*). On a hit it returns the cached body
**without executing the action**.

**So two authenticated users who sent the same `Idempotency-Key` to the same path within 24 hours: the second
user's request never reached the handler and came back 2xx carrying the first user's response.** In this product
that is a medication order, an expense claim or an HR document that **reported success and did not happen**. The
cross-user disclosure of the replayed body is real and is the *second* consequence.

**No attacker is required.** Any client deriving its key deterministically — a sequence number, a payload hash,
a date — collides **systematically** across users, and nothing constrained the header's format. The attribute is
applied **371** times.

### The key, before and after

```
before:  idempotency:{path}:{header}
after:   idempotency:{userId}:{path}:{header}
```

The user id goes **first** so `RemoveByPrefixAsync("idempotency:")` still matches everything, and per-user
eviction becomes expressible.

### The user id alone — not the facility

A user belongs to one identity whichever facility they are acting in, so the id is **already narrower than any
tenant key**. Adding a facility would narrow it *further* and break a legitimate replay: the same user retrying
after their facility context changed would execute the command twice, which is the exact failure the filter
exists to prevent. Stated rather than left implicit.

### No identity means no caching, by decision

Every `[Idempotent]` endpoint sits behind `[Authorize]`, so a null `UserId` should be unreachable. If it ever
happens the filter **runs the action and caches nothing**. It must never fall back to the old shared key — that
is the defect. Executing is the safe direction: the request is performed exactly once and no entry is written
that another caller could collide with. The only cost is that such a caller gets no replay, which is already
what a request with no header gets.

### The header is now bounded at 256 characters, and an over-long one is refused

Seven times a GUID, so no real client reaches it. **Refused (`Idempotency.KeyTooLong`, 400) rather than silently
ignored**, because a client that asked for a replay guarantee and quietly did not get one is the same class of
bug as the shared key. **The risk is stated plainly: any existing client sending more than 256 characters will
start getting 400s** — I cannot measure client behaviour from here, which is why the bound is deliberately
generous. **No charset bound was added**: clients may legitimately use arbitrary opaque strings, and guessing at
a permitted alphabet is a bigger compatibility risk than an unbounded alphabet is a defect.

### Entries already cached under the old shape

They **age out within 24 hours** and are never read again, because every lookup now uses the new key. Nothing
needs purging. During that window a stale entry is simply unreachable — which is the correct outcome, since it
is the entry that could have been served to the wrong caller.

### Files

- `…/GreenLand.API/Middleware/IdempotentAttribute.cs`
- `backend/tests/GreenLand.API.Tests/Middleware/IdempotentAttributeTests.cs` — **5 new tests** (11 total)

**No migration.** One middleware file; the cache implementation and which endpoints carry the attribute are
both untouched.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~Idempot|FullyQualifiedName~Cache"`:
**49 passed, 0 failed, 0 skipped** (API 11, Domain 5, Application 33) against a baseline of **44** (API 6).

**Seen red first**: with the filter reverted and the tests in place, **3 of 11** fail —

> ```
> A_second_user_with_the_same_key_on_the_same_path_runs_its_own_command   Assert.Equal() Failure  Expected: 1
> A_caller_with_no_identity_runs_the_action_and_caches_nothing            Assert.Equal() Failure  Expected: 1
> An_absurdly_long_key_is_refused_rather_than_ignored                    Assert.Equal() Failure  Expected: 0
> ```

`Expected: 1` on the invocation count is the defect in one line: **the second user's command ran zero times.**
The eight that pass either way are the six pre-existing tests plus the two controls — the same user retrying
still replays (**the feature**), and a key at exactly 256 characters is still honoured. No database.

## HIS-235 · A mandatory onboarding task may be skipped and has to say why; a task that demands evidence cannot be closed without it · 2026-09-25

`EmployeeActivationGate` refuses activation while a mandatory onboarding task is `Pending` or `InProgress` —
and **`OnboardingTaskStatus` has four members, so a `Skipped` mandatory task satisfied it.** Skipping was
unguarded at all three layers: the entity never looked at `IsMandatory`, the handler checked only existence and
status, and the validator's two rules left the reason **optional**. So **a mandatory task could be skipped with
no reason recorded at all, and the employee then activated** — and since both handlers count `Skipped` as done
when computing `allDone`, skipping everything reported the onboarding `Completed`.

### A port, and the shape is not the obvious one

`PreparationSafetyCheck` states the same hazard one module over and was read first:

> *"'Not applicable' on a mandatory containment control is how a control gets skipped quietly; **it has to say
> why**."*

It enforces a reason rather than forbidding the act, and that is right here too: **forbidding the skip would be
wrong**, because an internal transfer genuinely does not need a new ID badge — which is why `Skip` exists. It
may be skipped, and it must say why.

### Three guards, each with a named failure

| rule | entity | handler code |
|---|---|---|
| a mandatory task needs a reason to be skipped | `OnboardingTaskInstance.Skip` | `OnboardingTask.MandatorySkipNeedsReason` |
| a task naming `RequiredEvidence` needs evidence to be completed | `OnboardingTaskInstance.Complete` | `OnboardingTask.EvidenceRequired` |

`RequiredEvidence` is declared on the template task **and** the instance and carried into two DTOs, and
`Complete` never looked at it — **the field was documentation rather than a rule.** The message repeats what is
required (*"This task requires evidence (Signed policy acknowledgement)"*), because a bare *"evidence is
required"* leaves the caller guessing which. Both guards throw from the entity and are prechecked in the
handler as a named `Result.Failure`, the pattern `FileGrievanceCommandHandler` documents.

### The gate decision: `Skipped` still satisfies it — and now on purpose

**This was the part to reason about rather than patch.** The answer is unchanged behaviour with a changed
status: it was true *by what the predicate's list left out*, and it is now stated.

**`Skipped` satisfies the gate, and it is defensible only because of the guard added above.** A skipped
mandatory task is now a recorded, justified act — a reason, an actor and a timestamp, by somebody holding
`hr:onboarding:write`. Before this change it was a silent waiver, and "skipped counts as done" was
indefensible. The gate exists to stop an employee going active while onboarding work is **unattended**; it is
not an override of a documented decision and should not become one.

**What blocking on a skip would have cost:** `Skip` would be unusable for exactly the tasks it was written for,
leaving a false `Complete` as the only route — trading a recorded exception for a lie.

So *"mandatory"* here means **somebody must deal with this and say what they did**, not *this can never be
waived*. The doc comment now says that, and says that if the reason requirement is ever removed this decision
must be revisited with it. `EmployeeActivationGate.IsStillOpen` names the open statuses so the two the gate
ignores are visibly excluded rather than merely absent, and a test walks every enum member against both it and
the inline SQL predicate — so **a fifth status would force a decision instead of silently inheriting
"closed"**.

### The completion stamps on a skip: kept, and recorded as a decision

`Skip` writes `CompletedAt`, `CompletedBy` and overwrites `EvidenceNote` with the reason — so a skipped task
carries completion stamps and the evidence field holds the reason it was *not* completed. **Kept:** one
timeline pair for *"when this task stopped being open, and who closed it"* is more useful than two nullable
pairs a reader has to combine, and `Status` travels beside them in `OnboardingTaskInstanceDto`, so nothing can
mistake a skip for a completion. The naming is the cost; splitting the fields is a migration and is banked
rather than smuggled in.

### Files

- `Domain/Entities/Hr/OnboardingTaskInstance.cs` — both guards, and the stamps decision written down
- `…/Hr/Employees/EmployeeActivationGate.cs` — `IsStillOpen`, and the decision in the doc comment
- `…/Hr/Onboarding/Commands/SkipOnboardingTask/SkipOnboardingTaskCommandHandler.cs`
- `…/Hr/Onboarding/Commands/CompleteOnboardingTask/CompleteOnboardingTaskCommandHandler.cs`
- `backend/tests/GreenLand.Domain.Tests/Entities/Hr/OnboardingSkipGuardTests.cs` (new, **8 tests**)
- `backend/tests/GreenLand.Application.Tests/Features/Hr/Onboarding/OnboardingSkipAndEvidenceTests.cs`
  (new, **2 tests**)

**No migration.** The gate's structure and its two callers are untouched, as are `StartOnboarding` and the
template model.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~Onboarding|FullyQualifiedName~SetEmployeeActive"`:
**15 passed, 0 failed, 0 skipped** (Domain 8, Application 7) against a baseline of **5** (Application only —
**this area had no domain coverage at all**, so the eight domain tests are its first).

**The block's own filter was corrected before use, and the correction checks out**: `~EmployeeActivation`
matches **zero** test files, while `~SetEmployeeActive` reaches `SetEmployeeActiveOnboardingGateTests` — the
gate's own coverage. Counts above are for the corrected filter.

**Seen red first**: with the entity reverted and the tests in place, **4 of 8** fail — the mandatory skip with
no reason, both whitespace-only reasons, and the evidence case — each with `Assert.Throws() Failure: No
exception was thrown`. The four that pass either way are the controls: a non-mandatory skip with no reason, a
mandatory skip with one, and completion with and without evidence where none is demanded. No database.

## HIS-234 · A grievance is not investigated by the person it is filed against, nor by the person who filed it · 2026-09-25

`AssignInvestigator` checked two things — the grievance was `Filed`, and the id was non-empty — and **nothing
anywhere compared the investigator to `AgainstEmployeeId`**. So a grievance filed against somebody could be
assigned to that same person to investigate, and because `Resolve` and `Dismiss` sit behind the same blanket
`hr:grievances:write`, they could close it too.

### A port, not a proposal

This codebase states the rule three times, each time thrown from the entity:

- `PharmacyBreakGlassAccess.Review()` — *"Break-glass access is not reviewed by the person who opened it."*
- `OnCallAssignment` — *"An employee cannot be their own backup."*
- `WorkflowDelegation` — *"A user cannot delegate to themselves."*

The break-glass one is the shape copied: an `ArgumentException` naming the parameter, from the layer that
cannot be bypassed. The handler then **prechecks the same comparisons and returns a named failure**, which is
the pattern `FileGrievanceCommandHandler` already documents for `Grievance.Create`'s throws — so a conflict is
a 400 with a code (`Grievance.InvestigatorIsTheAccused`, `Grievance.InvestigatorIsTheComplainant`) instead of
an unhandled exception and *"An unexpected error occurred."*

### The complainant is barred too, and that was a decision

The task left it open. **Yes** — `EmployeeId` is refused as well, because all three precedents say the same
thing in different words: *the actor may not be the subject of their own review*. The complainant is as
interested a party as the accused; a grievance whose outcome is recorded by the person who raised it is not an
investigation. And the case it would leave open is real: an Employee Relations User who files a grievance is
exactly the person with the access to investigate it.

### Both ids are nullable, and the guard is built around that

- **A grievance against no named person** (`AgainstEmployeeId == null`) — about a rota or a process — can be
  assigned to anyone.
- **An anonymous grievance** (`EmployeeId == null` by construction; `Create` throws otherwise) can be assigned
  to anyone.

Comparing a `Guid` to a null `Guid?` is false, so neither is blocked. Both have their own test, because a
guard that refused a whole category of grievance to fix one case would be worse than the defect.

### The exposure, not inflated

Only **two** seeded roles hold `hr:grievances:write` — Employee Relations User and HR Auditor/Read Only — and
`hr:grievances` sits in `RestrictedFromAdministratorPermissionPrefixes`, so even Administrator is excluded.
**This is not "any manager can bury a complaint about themselves."** It is a grievance filed against an
Employee Relations User, investigated and closed by that same user — which is precisely the complaint a
grievance process has to handle, since complaints about Employee Relations land in Employee Relations.

### ⚠ `Resolve` and `Dismiss`: reported, not fixed — and the hole is a different shape

Neither takes an actor. `Resolve(outcome, notes, resolvedAt)` and `Dismiss(reason, dismissedAt)` record the
outcome and the time, and their handlers do not inject `ICurrentUserService` at all. So:

- **The conflict-of-interest rule cannot be enforced there today**, because there is no actor to compare
  against. This is not the same defect with a second instance; it is the absence of the input the defect needs.
- **Who closed a grievance is only recoverable from `AuditableEntity.UpdatedBy`**, a mutable username string.
  HIS-157 settled that this is unsuitable for a control — it is why `JournalEntry.CreatedByUserId` became a
  typed `Guid`. The same argument applies here.

Closing that needs a typed actor column, a migration, and a decision about whether closing a grievance is a
maker-checker action at all. **Left for planning, with the evidence above.**

### Files

- `Domain/Entities/Hr/Grievance.cs` — two guards in `AssignInvestigator`
- `…/Hr/GrievanceManagement/Commands/AssignGrievanceInvestigator/AssignGrievanceInvestigatorCommandHandler.cs`
  — the two named prechecks
- `backend/tests/GreenLand.Domain.Tests/Entities/Hr/GrievanceInvestigatorConflictTests.cs` (new, **6 tests**)
- `backend/tests/GreenLand.Application.Tests/Features/Hr/GrievanceManagement/AssignGrievanceInvestigatorConflictTests.cs`
  (new, **4 tests**)

**No migration** — a domain guard and a handler precheck; no schema change.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~Grievance"`: **35 passed, 0 failed, 0 skipped**
(Domain 23, Application 12) against a baseline of **25** (Domain 17, Application 8). The ten new tests are the
whole delta.

**Seen red first, in both layers.** With both files reverted and the tests in place:

> ```
> Domain       ThePersonItIsFiledAgainst_CannotInvestigate   Assert.Throws() Failure: No exception was thrown
> Domain       ThePersonWhoFiledIt_CannotInvestigate         Assert.Throws() Failure: No exception was thrown
>              Failed: 2, Passed: 21, Total: 23
> Application  AssigningTheAccused_IsANamedValidationFailure      Assert.True() Failure  Expected: True
> Application  AssigningTheComplainant_IsANamedValidationFailure  Assert.True() Failure  Expected: True
>              Failed: 2, Passed: 10, Total: 12
> ```

`Expected: True` on `result.IsFailure` is the defect in one line: **assigning the accused as investigator
succeeded.** The six that pass either way are the controls — the two null cases, the uninvolved employee, the
empty guid keeping its own message, and the unknown employee keeping its own code. No database.

## HIS-233 · A fixed-term contract that has run out is no longer paid, and no longer sets end-of-service · 2026-09-25

**Nothing in this system sets `ContractStatus.Expired`.** `EmploymentContract.MarkExpired()` is defined and has
**no caller anywhere** — every `.MarkExpired()` call site in the solution belongs to a compliance exception, a
credential, an offer or a work authorization. So a fixed term that simply ran out while the employee stayed
remains `Active` for ever, and the two paths that spend money selected on status alone:
`PayrollCalculationRunner` **kept paying it**, and `FinalSettlementCalculator` **computed end-of-service from
its `BaseSalary`**.

### No status is flipped, and that is the point

HIS-212 examined this exact entity and recorded *"NO JOB — the flip is dangerous"*, because `Status == Active`
is read in **22 files** and moving the ground under all of them to fix two is the wrong trade. It was right.
The fix is a date predicate at the reads that spend money; **all 22 of those files are untouched**, no job is
added, and `MarkExpired` is left exactly as it is.

### The predicate is this codebase's own, not one invented here

`WorkforceCostingCalculator.cs:126` and `WorkforcePlanningCalculator.cs:66` already answer this question, twice,
as a **period overlap**:

```
where be.Status == BenefitEnrollmentStatus.Active
   && be.EffectiveFrom <= periodEnd && (be.EffectiveTo == null || be.EffectiveTo >= periodStart)
```

Status **and** dates, with the **start** bounded too — which is what additionally excludes a **future-dated**
contract, a case a simple "has not ended yet" test lets straight through. That shape is applied here.

### The four money paths, each decided rather than swept

| path | what happened |
|---|---|
| `PayrollCalculationRunner:83` | **bounded, overlap form** — it has a period (`run.PayPeriodStart`/`PayPeriodEnd`), so a term ending mid-month still gets paid for the part that was worked |
| `FinalSettlementCalculator:66` | **bounded, point form** — a settlement is as of one day (`lastWorkingDate`), so the overlap collapses; the start bound is kept for the same reason |
| `CalculateFinalSettlementCommandHandler` — the gate **and** the currency lookup | **bounded, and not optional.** The calculator now refuses a lapsed contract; had the gate still accepted one, the command would pass its own check and then settle against a `baseSalary` of **0** — reporting success for a settlement of nothing. A gate and the calculation behind it have to ask the same question. The currency lookup is bounded for the same reason: it must name the currency of the contract the money came from |
| `GetEmployeeCompensationSummaryQueryHandler:26` | **deliberately NOT bounded — see below** |

### Why the compensation summary is left alone, stated rather than skipped

It is the one path that **authorises no payment** — a read-only screen showing an employee's current salary and
their band. Bounding it would replace a stale salary with `activeContract?.BaseSalary ?? 0m` = **0**, and "this
employee earns nothing" is a *worse* misstatement on a manager's screen than a figure from a contract that
ended last month. Saying "the contract has lapsed" properly needs that state in the DTO and on the page, which
is a UI change and outside this task. **So this is not "correct unbounded" — it is "not safely fixable here",
and it is in the follow-ups as its own decision.**

### The surveillance question, answered from the code

**No — `ContractExpiryNotificationJob`'s window stays forward-only**, and the reason is that the backward view
already exists and was built deliberately. `GetDataQualityDashboardQueryHandler:127` counts exactly this
population — `Status == Active && EndDate != null && EndDate < today` — and its own doc comment says why it is
separate:

> *"an `EmploymentContract` past its own `EndDate` that is still `ContractStatus.Active` — a real
> data-integrity smell **distinct from `ContractExpiryNotificationJob`, which only notifies ahead of the date
> rather than flagging a contract that has already lapsed** without anyone updating its status."*

Extending the job backwards would duplicate a metric that exists, in a channel that pesters people daily,
about contracts a dashboard already lists. **The division of labour is documented, and the job's forward-only
window is the correct half of it.** The block was right that the window looks like a gap; it is covered, just
not by the job.

### Files

- `…/Hr/PayrollRuns/PayrollCalculationRunner.cs`
- `…/Hr/Offboarding/FinalSettlementCalculator.cs`
- `…/Hr/Offboarding/Commands/CalculateFinalSettlement/CalculateFinalSettlementCommandHandler.cs` (gate + currency)
- `backend/tests/GreenLand.Application.Tests/Features/Hr/Contracts/LapsedContractIsNotPaidTests.cs`
  (new, **8 tests**)

**No migration, no status flip, no new job.**

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~Payroll|FullyQualifiedName~Contract|FullyQualifiedName~Settlement"`:
**152 passed, 0 failed, 0 skipped** (Domain 42, Application 110) against a baseline of **144**. The eight new
tests are the whole delta, and the 102 pre-existing ones in that filter still pass — which is the number that
matters for a change to what payroll selects.

**Seen red first**: with the three files reverted to HEAD and the tests in place, **3 of 8** fail —

> ```
> AFixedTermThatRanOutBeforeThePeriod_IsNotPaid          Assert.False() Failure  Expected: False
> AFixedTermThatRanOutBeforeTheLastWorkingDay_SetsNoEnd… Assert.Equal() Failure: Values differ  Expected: 0
> AContractThatHasNotStartedYet_IsNotPaid               Assert.False() Failure  Expected: False
> ```

`Expected: False` is the defect in its plainest form: **payroll returned success for a contract that ended two
months before the period.** The five that pass either way are the controls — open-ended paid, still-running
paid, ending-mid-period paid, open-ended settles, term-ending-exactly-on-the-last-day settles — and they are
what say the guard narrowed rather than stopped matching. No database.

## HIS-232 · The keyboard guard checks all 67 pharmacy pages instead of a hand-written list of ten · 2026-09-25

`keyboard-access.spec.ts` derived its population from a list typed into the source. The list said **ten**; the
app has **67 `*.page.ts` files across 42 feature folders**. **Fifty-seven pages were unchecked**, and seven
icon-only buttons on six of them had no accessible name — a screen reader read "button" and the user had to
guess.

### The failure mode that was covered, and the one that was not

A hand-kept population fails two ways. **Entries going stale** was covered, deliberately and well: a test
asserted every listed file still existed, *"A renamed page would otherwise make this whole suite pass by
checking no files at all."* **Entries never being added** was not covered at all — **a new page was simply
never checked and nothing said so.**

The numbers say the rest: 35 feature folders when HIS-130 wrote the list, 64 pages when this was raised, **67
today**. A hand-kept population against a growing app gets worse on its own, and this one did, measurably,
twice.

So the population is now **derived by glob** and only the **exclusions** are hand-kept. That inverts the
failure mode, which is the entire point: **before, forgetting to add a page produced silence; now, forgetting
to exclude one produces a failing test.**

### What the derived population actually caught — and what it did not

| check | offending lines across 67 pages |
|---|---|
| icon-only `p-button` with no accessible name | **7**, on 6 pages |
| positive `tabindex` | **0** |
| click handler on a plain `div`/`span`/`li`/`td` | **0** |
| decorative `pi` icon not `aria-hidden` | **0** |

All seven were the same defect on row-action buttons — remove, edit, view, decision history — in tables
written after HIS-130 named its ten. **All seven are fixed; nothing is excluded.**

| page | control | label used |
|---|---|---|
| `compounding/protocols.page.ts:339` | remove a band | `common.remove` |
| `formulary/formulary-list.page.ts:253` | decision history | `formulary.historyTitle` |
| `locations/location-list.page.ts:235` | edit | `common.edit` |
| `medications/medication-form.page.ts:304` | remove a synonym | `common.remove` |
| `medications/medication-list.page.ts:138` | view | **`common.view`** (new) |
| `products/product-list.page.ts:284` | remove a facility | `common.remove` |
| `products/product-list.page.ts:398` | edit | `common.edit` |

Six of the seven reuse keys that already existed, so **one new translation key** was needed — `common.view`,
added to both `en.json` and `ar.json`. Every label goes through the translate pipe, as the twelve existing
`ariaLabel` call sites in this app already do.

### The exclusions list ships empty, and that is a finding rather than an oversight

The task expected many failures and asked me to fix what was cheap and exclude what was not, with a reason per
exclusion. **Seven lines were all cheap, so the list is empty.** The mechanism still ships, with its reason
written down: the next page that cannot be fixed cheaply has somewhere to go that *forces* a sentence. Two
tests defend it — one refuses an exclusion naming a file that no longer exists, one refuses an exclusion whose
reason is too short to be one.

### The existence test is gone, and this accounts for it

It asserted that every listed page existed. **A derived population cannot name a file that does not exist**, so
that test could no longer fail for any reason — a test that passes by construction, which is worse than no test
because it reads like cover. It is replaced by two things: `everyExclusionStillNamesARealPage`, which moves the
anti-rot check to the one list still hand-kept, and a population-size assertion, because **a glob that matches
nothing would pass every check below it** — the one way a derived population can still lie.

### The shape, stated for the two candidates that will cite it

**Derive the population; hand-keep only the exceptions; make each exception carry a reason the test enforces;
and guard the derivation itself against matching nothing.** The other two hand-kept-population candidates —
HIS-150's ten reflection guards and the 98-prefix translation table — can copy that directly.

### Files

- `…/shared/keyboard-access.spec.ts` — population derived, exclusions added, existence test replaced
- the six pages above, one `[ariaLabel]` each (seven in total)
- `public/i18n/en.json`, `public/i18n/ar.json` — one key, one line each

**No backend change, no other frontend app.**

### Verified

`npx nx run-many -t lint test build -p his-shared his-pharmacy --skip-nx-cache`: **lint, test and build green
for both projects.** his-shared **129 tests** (unchanged); his-pharmacy **198 → 200** — minus the retired
existence test, plus three new ones over the derivation and the exclusions.

**Seen red first, twice.** With the population derived and the pages unfixed, the guard failed naming all seven
lines with their file, line number and source. And for the acceptance that matters — *does a page added
tomorrow get checked?* — a throwaway page with an unlabelled icon button was added, caught by name
(`shared/his232-throwaway.page.ts:9`), and deleted; the suite returned to 200 passed.

## HIS-240 · CI was red on every push before it built anything — four causes, each hiding the next · 2026-09-25

The backend job now runs to green: **2,865 tests, `Skipped: 0`**, and the migration-drift check executes for the
first time on this branch. It took five commits because there were **four** separate defects stacked in one
step, and the original code discarded the evidence that would have separated them.

### The four causes

**1. The service port was random.** `ports: - 5432` publishes the container's 5432 to a **random ephemeral host
port** — `32862`, `32865`, `32866`, `32869` on successive runs — and three places assumed 5432. The readiness
loop polled a port nothing was listening on, ran its full 30 × 2 s and killed the job after exactly 60 seconds.
All references now read `job.services.postgres.ports['5432']` through one step-level variable.

**2. `pg_isready` is not installed on the runner.** This is why fixing the port alone changed nothing: on the
next run the port resolved correctly (`POSTGRES_HOST_PORT: 32865`, matching `docker port`) and the container was
reported **healthy**, and the step *still* failed for 60 seconds. With `>/dev/null 2>&1` on the probe, **a
missing binary is indistinguishable from an unreachable server.** The step now uses `pg_isready` when present
and falls back to a bash TCP connect, which needs nothing installed and answers the question that actually
matters — is the *published* port reachable from where the tests connect. The green run says so in its own
words: *"note: pg_isready is not installed on this runner; probing the published port over TCP instead."*

**3. `dotnet tool install --version` refuses a downgrade** — *"The requested version 10.0.11 is lower than
existing version 10.0.12"* — and so does `dotnet tool update --version`. On a self-hosted runner the global tool
store persists between runs, so a box that has ever installed a newer `dotnet-ef` failed for ever. The step now
installs the pin when absent, updates when the installed one is older, and **accepts a newer one, saying so**.
`--allow-downgrade` would have worked and would have been wrong: the box is shared, and the pin is not what has
to match — `MigrationBaselineTests` asserts the EF Core *runtime* version stamped into the adopt scripts, not
the CLI that reads the model.

**4. The global tool store is not on PATH.** The cause hiding behind all three. GitHub-hosted images put
`~/.dotnet/tools` on PATH; this box does not — so even a *successful* install left `dotnet ef` unusable, and the
run that finally got the version logic right printed *"dotnet-ef 10.0.12 is newer than the pin; using it"* and
then failed on the next line with *"a dotnet-prefixed executable with this name could not be found on the
PATH"*. `dotnet tool list --global` sees the tool because it reads the store; **running it needs the directory
on PATH, and those are different things.** The step appends it to `$GITHUB_PATH` for later steps and exports it
for its own, then prints `dotnet ef --version` as proof the tool is runnable rather than merely listed.

### ⚠ My first attempt stopped the workflow compiling, and only CI could show it

Putting the port expression in the **job-level `env:`** block is invalid: the `job` context is not available in
`jobs.<job_id>.env`, only inside steps. The symptom is worth recognising — the run appears with **zero jobs**
and the **file path** `.github/workflows/ci.yml` where the workflow name should be. **The YAML was valid; the
workflow was not**, and a local `js-yaml` parse cannot tell the difference. That is the argument for adding
`actionlint`, which is in the follow-ups.

### Why not `ports: - 5432:5432`, the shorter fix

The runner also runs PostgreSQL natively. A fixed bind either fails outright or — far worse — succeeds and
`Host=localhost;Port=5432` silently points the tests at the box's own server, so `PostgresFixture` builds
template databases somewhere real and the suite passes **against the wrong server**. A loud failure would have
become a silent one. The reasoning now sits beside `ports:` so nobody "fixes" the odd-looking bare form.

### The readiness guard was right, and is stronger now

It exists because `[RequiresPostgresFact]` tests **skip** when the server is unreachable, so a container that
never came up would have turned the job **green while proving nothing**. It caught a real misconfiguration and
refused to continue — **four times**. Its retry count, timeout and `exit 1` are unchanged. Added: an explicit
refusal when the port expression resolves to empty, and **the last probe's output printed before the error**.
That omission is the whole reason this took five commits: the guard failed correctly every time and never said
why.

### Files

- `.github/workflows/ci.yml` — the port read once from the job context, a probe that does not assume a client
  binary, a tool step that tolerates a newer tool and puts it on PATH, and comments recording each cause.
  **Nothing in `backend/` changed, in any of the five commits.**

### Verified — by the CI run, which is the only thing that could verify it

Backend job **success** on `c830f146`:

> ```
> note: pg_isready is not installed on this runner; probing the published port over TCP instead.
> Postgres is reachable on localhost:32869.
> Passed! - Failed: 0, Passed: 1730, Skipped: 0, Total: 1730  - GreenLand.Domain.Tests.dll
> Passed! - Failed: 0, Passed:   71, Skipped: 0, Total:   71  - GreenLand.API.Tests.dll
> Passed! - Failed: 0, Passed: 1016, Skipped: 0, Total: 1016  - GreenLand.Application.Tests.dll  (Inventory)
> Passed! - Failed: 0, Passed:   48, Skipped: 0, Total:   48  - GreenLand.Application.Tests.dll  (standing guards)
> dotnet-ef 10.0.12 is newer than the pin (10.0.11); using it. Any 10.x CLI reads this model.
> 10.0.12
> No changes have been made to the model since the last migration.
> ApplicationDbContext matches its migrations.
> ```

**`Skipped: 0` is the load-bearing number.** `RequiresPostgresFactAttribute` sets xUnit's `Skip`, so a Postgres
test that could not reach a server would appear in the Skipped column. Zero means the fixture connected to the
service container on the assigned port — evidence, not a comfortable absence.

**The migration-drift check ran for the first time in CI on this branch** (it sat behind the broken tool step)
and reports no drift — which independently confirms HIS-229's squash and HIS-230's migration.

Locally, unchanged as it must be: `dotnet test --no-build -c Release --filter "FullyQualifiedName~Persistence"`
→ **34 passed, 0 failed, 0 skipped**.

## HIS-231 · A payroll account mapping now has to name a real, active, postable account · 2026-09-25

`CreatePayrollAccountMappingCommandHandler` resolved the payroll component and the cost centre, refused either
if missing — and accepted `AccountCode`, the field the mapping exists for, as **any non-empty string**. It now
resolves the code against `Billing.Accounts` and refuses three cases, each by name.

### Why the check was never written: a comment that was true when it was written

`PayrollAccountMapping`'s own summary said *"no Chart of Accounts entity exists anywhere in this build to
foreign-key against, so this stays an HR-editable reference table a human keys real account codes into."* That
was accurate once. `Billing.Account` has since shipped with `Code`, `IsActive` and `IsPostingAccount`, and the
GL's own posting path checks all three before money touches an account. **The comment outlived its truth and
became the standing reason not to look.** Both stale comments are corrected — see below.

### What it cost

`GeneratePayrollJournalEntryCommandHandler` resolves each payroll component through this mapping, builds a
balanced double-entry journal, and takes a **SHA-256 checksum over the sorted lines**. A typo'd or header
account code was accepted silently, **checksummed as if correct**, and surfaced only when a human keyed the
export into whatever system receives it — at which point the integrity hash certifies the wrong thing
faithfully. The journal balanced; it just named an account that could not receive a posting.

### Three refusals, named separately

| case | code | message |
|---|---|---|
| the code does not exist | `PayrollAccountMapping.AccountNotFound` | *Account '9999' does not exist in the chart of accounts.* |
| the account is inactive | `PayrollAccountMapping.AccountInactive` | *Account '5199' is inactive and cannot be mapped.* |
| the account is a header | `PayrollAccountMapping.NotPostingAccount` | *Account '5000' is a header account and cannot receive postings.* |

The estate has both shapes — `AddBudgetLine` folds all three into *"must be an active posting account"*,
`CreateSystemJournalEntryCommandHandler` names the header case on its own. **Separate here** because a typo, a
retired account and a header are three different corrections for whoever is keying a chart of accounts, and one
combined message makes them guess. The header wording is reused **verbatim** from the GL so one rule is not
described two ways.

### `AccountName` is now taken from the chart, not from the request

**Stated because it is a behaviour change**: the request still carries `AccountName` and the API shape is
unchanged, but what gets stored is the resolved account's name. Two sources for one fact drift — a mapping
created today with a correct label keeps it after the account is renamed tomorrow, and nothing reconciles them.
The name is only ever read by a human reading the export, so the chart is the better authority. A caller who
sends a different name is not refused; their value is simply not the one persisted.

### The update path: there is none, and that is the finding

`SetPayrollAccountMappingActive` is the only other command, and it toggles `IsActive` only. `PayrollAccountMapping`
exposes no method that changes `AccountCode` or `AccountName` after creation. **So the create-only guard is
complete rather than partial** — there is no second site to miss. Changing a mapping's account means
deactivating the row and creating another.

### The two stale comments

`PayrollAccountMapping` — *"no Chart of Accounts entity exists anywhere in this build to foreign-key against"* —
and `PayrollJournalEntry` — *"no GL/accounting system exists anywhere in this build to post into"* — both now
state the correct position: **a ledger exists; whether payroll should post into it is undecided and tracked.**
Neither class's behaviour changed. Nothing posts anything.

### Files

- `…/Hr/PayrollAccounting/Commands/CreatePayrollAccountMapping/CreatePayrollAccountMappingCommandHandler.cs`
- `Domain/Entities/Hr/PayrollAccountMapping.cs`, `Domain/Entities/Hr/PayrollJournalEntry.cs` (comments only)
- `backend/tests/GreenLand.Application.Tests/Features/Hr/PayrollAccountMappingAccountGuardTests.cs`
  (new, **6 tests**)

**No migration.** A foreign key from `PayrollAccountMapping` to `Accounts` was out of scope and is banked as a
follow-up — and it is now **affordable**, which it was not when this task was written: HIS-229's squash left
the folder at 195,399 lines across 5 files, 32.6 % of budget.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~Payroll|FullyQualifiedName~Account"`:
**178 passed, 0 failed, 0 skipped** (Domain 45, Application 133) against a baseline of **172**. The six new
tests are the whole delta.

**Seen red first**: with the three guards disabled and the name taken from the request — the behaviour exactly
as it shipped — **4 of 6** fail, the three refusals and the name test. The two that pass either way are the
controls: a valid posting account is still accepted, and a code with surrounding space still resolves. No
database, no server.

## HIS-230 · A person can choose the language they are written to in, and a workflow step now writes to each recipient in theirs · 2026-09-25

**What a user gets.** A preferred language on their own account (`GET`/`PUT /users/me/preferences/language`),
and workflow notifications rendered in it. Two approvers on the same step, one reading Arabic and one reading
English, each receive their own — which is what §35 asks for and what was not possible before.

### Why the locale-aware renderer HIS-207 shipped could never select anything but English

`RenderFromTemplateAsync` read the locale from the **workflow instance context**, because that was the only
place available: the context is serialised at `StartWorkflowCommandHandler`, long before recipients are
resolved. And **there was no per-user preferred language anywhere in the system** — `AppUser` had none and
`WorkflowNotificationPreference` carries channel toggles only. So the renderer could honour a locale nobody
could set, and in practice every instance carried no locale key at all and everything rendered `en`.

Carrying the **initiator's** language instead would have kept the render path untouched and met nothing: an
Arabic-speaking approver would still have received English whenever an English-speaking colleague started the
workflow.

### So the render moved inside the recipient set — once per locale, not once per person

The locales across a step's recipients are resolved with **one** query, then each distinct locale is rendered
**once**. A step notifying forty people costs the same template lookups as one notifying two, provided they
read the same languages; with this product's two languages the worst case is two renders per step whatever the
recipient count. Two tests hold that: three recipients over two locales must cost exactly **2** template
queries, and three recipients over one locale exactly **1** — the number a single render cost before.

### The fallback is unchanged, and that is the property that had to survive

- **No preference** — every user today — takes the instance's locale, exactly as before.
- **A preference with no published template** falls back to `en` inside HIS-207's renderer, untouched.
- **A step with no `TemplateCode`** renders its inline title and body once for everybody; there is nothing
  localised to choose between, and no template is queried at all.

### ⚠ There is no template seeding anywhere in this system

One production writer (`CreateWorkflowTemplateCommandHandler`) and an empty table in a fresh database. So
`RenderFromTemplateAsync` already returns `Workflow.TemplateNotPublished` for any step with a `TemplateCode`
until somebody authors one, and **the `en` fallback is a fallback between rows that exist, not a guarantee
that one does.** The tests author every template they rely on; a reader who assumes seed data will misread the
fallback.

### The field is on `AppUser`, and null is a value

Null means *no preference*, which is not the same as English — it means "whatever the sender would have sent
anyway". That is what makes the column safe to add to every existing row: **nothing changes for anybody until
they choose.** Blank clears it back through the same call, so a person can undo their choice without a second
endpoint. The value is a constrained code (`en`, `ar`) validated in the entity and in the validator, not free
text: it has to match `WorkflowNotificationTemplate.Locale` exactly, and a free-text box would let somebody
save `"Arabic"` and silently receive English for ever.

### Files

- `Domain/Entities/Shared/AppUser.cs` — `PreferredLanguage`, `SupportedLanguages`, `SetPreferredLanguage`
- `Features/Shared/UiPreferences/UserLanguageFeature.cs` (new) — the self-scoped get/set pair
- `Controllers/Shared/UserPreferencesController.cs` — `GET`/`PUT .../preferences/language`
- `Features/Workflow/Engine/WorkflowEngine.cs` — the recipient-loop render and `RecipientLocalesAsync`
- `Configurations/Shared/AppUserConfiguration.cs`, `Migrations/20260925095322_AppUserPreferredLanguage`
- `backend/tests/GreenLand.Application.Tests/Features/Workflow/WorkflowRecipientLanguageTests.cs`
  (new, **9 tests**)

**Migration: one nullable `character varying(16)` column on `shared."AppUsers"`.** The folder is now
**195,399 lines across 5 files — 32.6 % of the 600,000 budget**, well under the 500,000 squash trigger, which
is the headroom HIS-229 was run to create.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~Workflow"`: **174 passed, 0 failed, 0 skipped**
(Domain 16, Application 158) against a baseline of **165**. The nine new tests are the whole delta.

**Mutation-checked**: making `RecipientLocalesAsync` ignore preferences — which is exactly HIS-207's behaviour
— turns **3 of 9** red, including the two that define the task
(`TwoRecipientsWithDifferentLanguages_EachReceiveTheirOwn` and `RenderingIsOncePerLocale_NotOncePerRecipient`).
The six that stay green are the fallback cases, which is the right split: they are the behaviour that must not
change. No application run, no server.

## HIS-229 · The fifth baseline squash, run because the guard said to and not because anything broke · 2026-09-25

`Baseline4` and the six migrations after it are retired into **`20260925083141_Baseline5`**. Nothing about the
schema changed, and no defect was fixed — this is the routine, and saying so plainly matters because the
previous squash was not routine.

| | before | after |
|---|---|---|
| Migrations folder | **455,205 lines / 15 files** — 75.9 % of the 600,000 compile budget | **143,417 / 3** — **23.9 %** |
| Headroom | 44,795 lines — **less than one migration** | **456,583** — eight or nine |
| Baseline | `20260923204326_Baseline4` | `20260925083141_Baseline5` |
| Deploy chain | 8 scripts | **10** |
| `MigrationBaselineTests` | 21 tests | **25** |

**The model snapshot is byte-identical before and after.** Same model, same generator, nothing about the
schema touched — which is HIS-141's drift check passing and the strongest single piece of evidence that a
squash changed only how migrations are *stored*.

### Why now, and why it is a scheduled task rather than a scramble

`MigrationsFolder_IsNotYetDueForARoutineSquash` fails at 500,000 lines. The folder stood at 455,205 and one
more migration costs roughly 52,000 — every migration's Designer file is a full copy of the model — so the
next schema change of any size would have taken it to about 507,000 and turned the guard red on every push.
The hard cap at 600,000 was never in danger. **That gap is the whole point of having two numbers**: HIS-157
needed one nullable column, found the folder at 89.4 % and had to stop and squash mid-feature. This one was
queued as its own task with its own acceptance, which is what the 500,000 trigger exists to produce.

### The six trigram indexes, carried by hand for the fifth time

A baseline is generated from the model, and EF cannot express an index on an expression, so the six `pg_trgm`
indexes from HIS-071 are never in a generated baseline. Losing them breaks nothing that *fails* — the
medication picker's `lower(name) LIKE '%term%'` simply becomes a sequential scan of the whole catalogue —
which is what makes this the step of the routine that silently loses something. They are re-added in
`Baseline5.Up` and dropped in `Down`, and **a new test now asserts them from the migration source**:
`TheBaseline_CarriesTheTrigramIndexes_ThatAGeneratedBaselineCannotContain`. The existing check is a Postgres
schema diff, which is `[RequiresPostgresFact]` and therefore **skips** on a machine with no server — so the
omission could ship from a laptop. The new one needs no database.

The other six retired migrations were each checked for `migrationBuilder.Sql`: none contains any, so nothing
else needed carrying.

### The deploy chain

Two new scripts, and the order between them is the one that matters:
`migrate-baseline-4-idempotent.sql` catches a database up to `JournalEntrySourceReferenceUnique`, then
`adopt-baseline-5.sql` collapses those seven history rows into the single `Baseline5` row. Both are no-ops on
a database that is already current, and `adopt-baseline-5.sql` deliberately does nothing to a database that is
*behind* — leaving the history alone keeps EF from mistaking a half-migrated schema for a complete one.

### Files

- `Migrations/20260925083141_Baseline5.cs` (+ `.Designer.cs`) replacing **seven** migrations (14 files)
- `deploy/baseline-4-migration-ids.txt`, `deploy/migrate-baseline-4-idempotent.sql`,
  `deploy/adopt-baseline-5.sql` (all new)
- `.github/workflows/deploy.yml` — link 5 uploaded and applied
- `backend/tests/GreenLand.Application.Tests/Common/Persistence/MigrationBaselineTests.cs` — the fifth link
- `docs/backend/Shared/migrations.md`, `CHANGELOG.md`

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~MigrationBaseline|FullyQualifiedName~Persistence"`:
**34 passed, 0 failed, Skipped: 0** (`MigrationBaseline` alone: **25**, up from 21). Then the whole suite:
**Passed 5,323, Failed 1, Skipped 0** of 5,324 — the one failure is `FacilityScopeCoverageTests`, the standing
escalation red since HIS-156.

**`Skipped: 0` is the load-bearing part of those lines.** The assertions that actually prove a squash —
`AdoptScript_OnAnEmptyDatabase_…` and `FreshDatabase_FromTheBaseline_HasTheSchema_TheLegacyMigrationsProduce`
— are `[RequiresPostgresFact]` and would skip **silently** without a server while the run still printed
`Passed!`. They ran.

**A trap worth recording, because it produced a wrong artefact that looked right.** The first
`dotnet ef migrations script --idempotent` was run with `--no-build` and silently emitted a script **two
migrations short**: `--no-build` loads the *Debug* assembly, which was stale, while everything else this
session builds Release. It printed no warning. The chain tests caught it. **Never generate a deploy artefact
with `--no-build`.**

## HIS-228 · Every test context now builds its save-changes interceptors from one shared roster — and adopting it caught a dispense that production would refuse · 2026-09-25

Production registers five save-changes interceptors. **Nine call sites across eight files each built their own
list, and not one of them matched production**, so there was no configuration under test that looked like the
deployed one. HIS-144 reported the shape of this in its own words — *"a guard registered only in production DI
passed 810/810 and proved nothing"* — and its remedy, *"adding an interceptor means three registration
sites"*, is exactly the kind of instruction that decays: there were **nine** by the time anyone counted.

`InterceptorRoster.Production()` is now the single composition point. Every test context builds from it; a test
that genuinely needs less says so with `.Without(typeof(…))` **and a comment giving the reason**, so an
omission is a decision on the record rather than a list that drifted. `InterceptorRosterTests` asserts by
reflection that every `ISaveChangesInterceptor` in the persistence assembly is in the roster, and that the
order production depends on is kept.

### ⚠ What adopting the full roster caught

`PharmacyOutboxInSameTransactionTests` seeded a `DispenseLine` that **names a stock lot and allocates
nothing** — the exact shape `DispenseLineAllocationGuardInterceptor` exists to refuse (HIS-106, HIS-144):

> *This save would write dispense line(s) … that name a stock lot but have no LotAllocation. A line that came
> from a lot has to say which lots and how much from each: without that the controlled-drug register records
> the custody chain against one lot, and the recall and cold-chain exposure reports do not see the line at
> all.*

**Five tests failed the moment the guard was present.** They had been asserting outbox behaviour against a
dispense that production would never have accepted. Fixed in the direction the guard points — the fixture now
allocates the whole quantity to its one lot — **not** by excluding the guard. This is the single concrete
false green this task was raised to find, and it was invisible to every count of passing tests.

### ⚠ Two things the task description had wrong, corrected here so they are not inherited

**The two shared fixtures were missing one interceptor, not three.** `SqliteInMemoryFixture` and
`PostgresFixture` already registered `AuditableEntitySaveChangesInterceptor` and
`DispatchDomainEventsInterceptor` alongside the two guards — the audit one since the test project was created
(`9f025e00`). They were missing only `OutboxSavingChangesInterceptor`. **So the claim that `CreatedAt` /
`ModifiedAt` were never stamped on the fixture path is false**, and no audit-stamp assertion anywhere was
reading its own setup. That was worth checking before acting on it, and it did not survive.

**There were eight files and nine call sites, not seven files.** `MinimumShelfLifeSweepOutboxTests` (added by
HIS-218) is a fifth test-local site, and `InventoryOutboxInSameTransactionTests` has two.

### The roster, before and after

| site | before | after |
|---|---|---|
| `Persistence/DependencyInjection.cs` | all five — **the reference, unchanged** | unchanged |
| `SqliteInMemoryFixture` | 4 of 5 (no outbox) | **all five**, from the roster |
| `PostgresFixture` | 4 of 5 (no outbox) | **all five**, from the roster |
| `PatientConcurrencyTests` | 2 of 5 (audit, dispatch) | **all five** |
| `PharmacyWriteConcurrencyTests` | 3 of 5 (child guard, audit, dispatch) | **all five** |
| `InventoryOutboxInSameTransactionTests` (main) | 2 of 5 (outbox, dispatch) | **all five** + its save counter |
| `InventoryOutboxInSameTransactionTests` (the control) | 1 of 5 (dispatch) | **four of five, `.Without` the outbox interceptor — that absence is the behaviour under test** |
| `PharmacyOutboxInSameTransactionTests` | 2 of 5 (outbox, dispatch) | **all five** + its save counter |
| `MinimumShelfLifeSweepOutboxTests` | 2 of 5 (outbox, dispatch) | **all five** |

The one remaining subset is documented at its call site: that test proves the handler still stages a row the
old way on a context **without** the outbox interceptor, so removing it is the point.

### Files

- `backend/tests/GreenLand.Application.Tests/TestDoubles/InterceptorRoster.cs` (new)
- `backend/tests/GreenLand.Application.Tests/Common/Persistence/InterceptorRosterTests.cs` (new, **4 tests**)
- The two fixtures and the five test classes above.

**No migration** — the migrations folder is unchanged at 455,205 lines across 15 files. **No production code
changed**: production DI is the reference, not the subject.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~Interceptor|FullyQualifiedName~Concurrency|FullyQualifiedName~Outbox"`:
**58 passed** (54 before; the four new roster tests are the whole delta), **and then the whole suite** —
which is the only thing that would catch this class of problem again:

> **Passed: 5,318, Failed: 2, Skipped: 0** of 5,320 — API **71/71**, Domain **1,730/1,730**, Application
> **3,517/3,519** (53 m 1 s).

Both failures are accounted for. One is the standing escalation `FacilityScopeCoverageTests`, red since
HIS-156 and waiting on a line of product intent. The other was a **real regression this run caught and the
per-task filters could not**: `PharmacyPlanCoverageTests` went red because HIS-226 is a pharmacy task and the
plan phase table still ended at HIS-221 — repaired in its own commit, guard re-run 2/2 green.

The reflection guard was **seen red first**: removing one interceptor from the roster fails it with the list,
not a boolean —

> ```
> Assert.Equal() Failure: Collections differ
> Expected: ["AuditableEntitySaveChangesInterceptor", "ChildInsertGuardInterceptor", "DispatchDomainEventsInterceptor", "DispenseLineAllocationGuardInterceptor", "OutboxSavingChangesInterceptor"]
> Actual:   ["AuditableEntitySaveChangesInterceptor", "ChildInsertGuardInterceptor", "DispatchDomainEventsInterceptor", "OutboxSavingChangesInterceptor"]
> ```

No database beyond the in-memory SQLite the fixtures already use; no server, no application run.

## HIS-227 · The report hub now advertises the permission the export actually enforces — and it was four of eight, not three of seven · 2026-09-25

`ReportCatalog` is a catalogue, not an export engine: 33 descriptors, each with a `Route`, an optional
`ExportPath` and a `PermissionCode`. `ListReportsQueryHandler` filters it by the descriptor's code, so **the
catalogue decides what a user sees**; the query behind `ExportPath` carries its own `IRequirePermission`, so
**the query decides what a user can get**. Nothing held the two together.

### ⚠ Four of the eight exports disagreed, not three of seven

| report | `ExportPath` | catalogue said | the query enforces | now |
|---|---|---|---|---|
| `inventory.issues` | `/inventory/ledger/issues` | `inventory:ledger:read` | `GetIssuesListQuery` → `inventory:issues:read` | **changed** |
| `inventory.cycle-counts` | `/inventory/cycle-counts` | `inventory:reports:read` | `ListCycleCountsQuery` → `inventory:cycle-counts:read` | **changed** |
| `inventory.recalls` | `/inventory/recalls` | `inventory:items:read` | `ListProductRecallsQuery` → `inventory:recalls:read` | **changed** |
| `inventory.adjustments` | `/inventory/adjustments` | `inventory:ledger:read` | `ListInventoryAdjustmentsQuery` → `inventory:adjustments:read` | **changed** |

The fourth was thought to be an export path pointing at nothing. It is live:
`InventoryAdjustmentsController.cs:30` sends `ListInventoryAdjustmentsQuery`. The earlier search looked for
inventory list queries with *Adjustment* in the name and found only HR's, because this one lives inside
`InventoryAdjustmentFeature.cs` rather than in a folder named after itself. **Nothing was removed; a fourth
mismatch was found.** The other four exports agreed already and are untouched.

### This was not a privilege escalation, and the fix direction is not arbitrary

The query's permission was always authoritative and always enforced, so **nobody could read data they were not
entitled to**. What was broken is the catalogue's usefulness: a user holding the query's code but not the
descriptor's could **export a report they never saw listed**, so the hub was not an inventory of what anyone
could extract. Every change is therefore **catalogue → query's code**; widening a query to match a descriptor
would have turned a broken affordance into a real disclosure.

### ⚠ The same code also gates saving a report filter, so some roles lose that

`SaveReportFilterCommandHandler` checks `HasPermission(report.PermissionCode)`, so narrowing a descriptor
narrows who may save a filter for it. Per changed report, the seeded roles that could save a filter before and
cannot now (Administrator holds every code and is unaffected):

- **Issues** — **Purchasing Officer** and **Inventory Controller** lose it (both hold `inventory:ledger:read`,
  neither holds `inventory:issues:read`). Storekeeper keeps it.
- **Cycle counts** — **Purchasing Officer**, **Purchasing Manager**, **Receiving & QA Inspector** and
  **Department Requester** lose it (all hold `inventory:reports:read`, none holds
  `inventory:cycle-counts:read`). Storekeeper and Inventory Controller keep it.
- **Recalls** — **Storekeeper**, **Purchasing Officer**, **Purchasing Manager** and **Department Requester**
  lose it. Receiving & QA Inspector and Inventory Controller keep it.
- **Adjustments** — **Purchasing Officer** loses it. Storekeeper and Inventory Controller keep it.

In every case the role losing the filter **could not export the report anyway** — the query would have refused
it — so what goes away is the ability to save a filter for a CSV they could never download. No role gains
anything it could not already do.


### Files

- `…/Features/Reports/ReportsHub.cs` — four descriptors, plus the invariant written on `ReportCatalog`.
- `backend/tests/GreenLand.Application.Tests/Features/Reports/ReportCatalogExportPermissionTests.cs`
  (new, **3 tests**)
- `backend/tests/GreenLand.Application.Tests/Features/Shared/ReportsHubTests.cs` — **one existing assertion was
  pinning the defect**: it asserted that a caller holding only `inventory:items:read` sees the **recalls**
  report listed. It now asserts the narrower list, and that recalls comes back for a caller holding
  `inventory:recalls:read`.

**No migration** — the migrations folder is unchanged at 455,205 lines across 15 files.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~Report|FullyQualifiedName~Permission|FullyQualifiedName~Inventory"`:
**1,676 passed, 0 failed, 0 skipped** (Domain 445, API 6, Application 1,225) against a measured baseline of
**1,673** (Application 1,222). The three new tests are the whole delta.

**Seen red first**: with the old codes in place the guard fails naming all four mismatches in one message —

> ```
> inventory.issues (/inventory/ledger/issues): catalogue says inventory:ledger:read, GetIssuesListQuery enforces inventory:issues:read
> inventory.cycle-counts (/inventory/cycle-counts): catalogue says inventory:reports:read, ListCycleCountsQuery enforces inventory:cycle-counts:read
> inventory.adjustments (/inventory/adjustments): catalogue says inventory:ledger:read, ListInventoryAdjustmentsQuery enforces inventory:adjustments:read
> inventory.recalls (/inventory/recalls): catalogue says inventory:items:read, ListProductRecallsQuery enforces inventory:recalls:read
> ```

The guard covers **8 descriptors with a non-null `ExportPath`** out of 33 reports, and a ninth export path
fails until somebody resolves it to a query. No database.

## HIS-226 · The pharmacy inbox labels its rows with HR's own word, and the reason it could never have silently unsubscribed is now written down · 2026-09-25

The two HR-sourced pharmacy inbox consumers re-declared the strings `"CredentialExpired"` and
`"EmployeeTerminated"` beside an `IntegrationEventTypes` catalogue that already declares both. They now
reference the catalogue, so the two places that name one event agree by symbol rather than by spelling, and
each literal appears **exactly once in the whole backend** — in the catalogue.

### ⚠ What this does not fix, because the feared failure does not exist

The task was raised on the premise that renaming the constant would leave the compiler silent while *"the
pharmacy credential path simply stops receiving"*. **Read against the code, that cannot happen.**
`CredentialExpiredIntegrationEventHandler` (HR, writes the outbox) and `CredentialExpiredPharmacyHandler`
(pharmacy, suspends the dispenser) are **siblings**: both are
`INotificationHandler<DomainEventNotification<CredentialExpiredDomainEvent>>`, so MediatR fans one in-process
domain event out to both. Pharmacy never reads the outbox, never read the constant, and `IInboxGuard` dedupes
on `(messageId, source)` — the message type is a **descriptive column**, not a matching key. The binding that
carries delivery is the generic type parameter, which was already a compile-time symbol.

So no clinical-safety path was at risk, and the change is worth making for a smaller and real reason: the
pharmacy governance screen shows the last `InboxMessages.MessageType` per source next to the
`OutboxMessages.EventType` HR writes for the same event, and a change to the vocabulary would have made **the
two halves of one story read differently** on that screen. `ThePublisherAndTheConsumerAreSiblingsOnOneDomainEvent`
now asserts the real binding, so the next reader does not have to re-derive it.

### The other five inbox consumers, surveyed rather than changed

| consumer | source | label | binds to |
|---|---|---|---|
| `CredentialExpiredPharmacyHandler` | `hr` | `CredentialExpired` | **the catalogue, as of this change** |
| `EmployeeTerminatedPharmacyHandler` | `hr` | `EmployeeTerminated` | **the catalogue, as of this change** |
| `DischargeMedicationFeature` | `emr` | `DischargeSummaryFinalized` | nothing — the string occurs once in the backend |
| `DoseDispositionFeature` | `emr` | `MedicationAdministrationRecorded` | nothing — occurs once |
| `PharmacyOrderIntake` | `emr` | `MedicationOrderEvent` | nothing — occurs once |
| `PharmacyReconciliationFeature` | `emr` | `MedicationReconciliationPerformed` | nothing — occurs once |
| `PharmacyAuthorizationWorkflowHandlers` | `workflow` | `PharmacyAuthorizationOutcome` | its own `PharmacyAuthorizationWorkflowCodes` constant, by symbol |

**The five `emr`/`workflow` labels are not the same defect and were deliberately left alone:** there is no EMR
event catalogue for them to agree with, so their labels are self-describing and have nothing to diverge from.
The `workflow` one already binds to a symbol.

### Files

- `…/Features/Pharmacy/Credentials/PharmacyCredentialFeature.cs` — two labels, one `using`, and a comment at
  each site saying what the binding is *not*.
- `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/PharmacyCredentialInboxBindingTests.cs`
  (new, **4 tests**)

**No migration** — the migrations folder is unchanged at 455,205 lines across 15 files.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~Integration|FullyQualifiedName~PharmacyCredential|FullyQualifiedName~Inbox"`:
**119 passed** against a baseline of **115** (measured, by holding the new file out of the build). The new
tests use the **real** `InboxGuard` rather than `FakeInboxGuard`, which discards the message type — which is
why no existing test could ever have seen this label. Mutation-checked: restoring the literal and altering one
character turns **2 of 4** red —

> `Assert.Equal() Failure: Strings differ` · Expected `"CredentialExpired"` · Actual `"CredentialExpiredd"`

No database.

## HIS-225 · A mistyped vital sign is refused instead of raising a false deterioration alarm · 2026-09-25

**Of the ten numeric fields on the vitals command, exactly one was bounded — `PainScore`, the one measurement
that does not feed the early-warning score.** The domain agreed: `VitalSigns.Create` guards the three ids and
`painScore is < 0 or > 10` and nothing else, so **pain was bounded twice and every NEWS2 parameter nowhere**.

### Why it was worse than untidy

`EarlyWarningCalculator` bands on ranges, so a mistyped value goes one of two ways. Outside every band the
calculator degrades honestly into `unscored`. **Inside a band it scores** — and a respiratory rate of 18 typed
as `180` lands inside the top band and scores maximum, so the system reports a patient deteriorating who is
not. That is the failure this closes, and it is why the fix belongs in validation rather than in the
calculator: the calculator's behaviour on a plausible number is correct, the number was not plausible.

### The same four measurements were already bounded one folder away

`SurgeryCommandValidators.cs:105-108` bounds heart rate, systolic, diastolic and saturation — **bounded when
recorded during anaesthesia, unbounded when recorded on the ward, and the ward is the path that feeds the
score.** Those four numbers are reused **verbatim**; a divergence between two validators over the same
measurement in the same product is worse than a bound that is loose by ten.

| field | bound | where the number comes from |
|---|---|---|
| `HeartRate` | 0–350 | theatre, verbatim |
| `SystolicBloodPressure` | 0–300 | theatre, verbatim |
| `DiastolicBloodPressure` | 0–250 | theatre, verbatim |
| `OxygenSaturation` | 0–100 | theatre, verbatim |
| `TemperatureCelsius` | 0–60 °C | catches 37 → `370`; above any survivable hyperthermia |
| `RespiratoryRate` | 0–120 /min | generous for neonatal tachypnoea; catches 18 → `180` |
| `WeightKg` | 0–650 kg | heaviest human ever recorded ≈ 635 kg, so it catches 70 → `700` |
| `HeightCm` | 0–300 cm | tallest ever 272 cm; catches 170 → `1700` |
| `BloodGlucose` | 0–2000 mg/dL | unit confirmed from `FhirExportExpansionFeature.cs:168` (LOINC 2339-0, `mg/dL`); admits extreme DKA/HHS, catches 100 → `10000` |
| `PainScore` | 0–10 | pre-existing, kept |

**These are typo bounds, not clinical ranges.** Every one is wide enough that no real patient is refused; the
target is an error of an order of magnitude, and a value that is merely unusual belongs in a clinician's
judgement rather than a 400. All ten rules are conditional, because every field is nullable and **a vital
nobody measured is not an invalid one** — without the null guard, recording a temperature alone would fail on
the nine fields left blank.

### And the update path, not only the create path

Both validators carry the identical ten rules. An update that accepts what a create refuses is the asymmetry
`BusinessRuleJsonRules` was written to close for HIS-163, and **a correction is at least as likely to carry a
typo as the original entry** — somebody re-typing a figure they have just been told is wrong.

### One thing this does *not* catch, recorded as a passing test rather than left implied

A saturation of 95 typed as `9.5` stays accepted: it is inside 0–100, and no bound on that field could refuse
it without also refusing a genuinely critical reading. `ASaturationOf9Point5_IsStillAccepted_AndThatIsHonest`
pins the limit. Catching it needs a *plausibility* rule ("a saturation below 50 is almost certainly a typo"),
which is a clinical decision, not a validation one.

### Files

- `…/Features/Emr/Vitals/Commands/RecordVitalSigns/RecordVitalSignsCommandValidator.cs`
- `…/Features/Emr/Vitals/Commands/UpdateVitalSigns/UpdateVitalSignsCommandValidator.cs`
- `backend/tests/GreenLand.Application.Tests/Features/Emr/Vitals/VitalSignsBoundsTests.cs` (new, **53 tests**)

**No migration** — nothing about storage changed, and the migrations folder is unchanged at 455,205 lines
across 15 files.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test --no-build -c Release --filter "FullyQualifiedName~VitalSigns|FullyQualifiedName~EarlyWarning"`:
**72 passed** (Domain 6, Application 66), against a baseline of **19**. The suite was **seen red before the
rules were trusted** — with the validators reverted to HEAD it fails **19 of 66**, e.g.

> `AValueAboveTheBound_IsRefusedByBothValidators(field: "RespiratoryRate", min: 0, max: 120)` —
> *the record validator accepted RespiratoryRate = 121*

No database.

## HIS-224 · Two HR document numbers stop counting rows, and a duplicate stops being a 500 · 2026-09-25

**Two changes, and the second had to land first.** `EssCreateMyExpenseClaimCommand` and
`CreateHrTicketCommandHandler` both numbered their documents with `CountAsync() + 1`. Both columns already
carry `IsUnique()`, so the database was always going to refuse the duplicate that produced — **and HIS
translated a unique violation nowhere**, so the caller got a raw `DbUpdateException` and a 500.

### The numbering

`IDocumentNumberGenerator` exists for exactly this and names the failure in its own summary: *"read-then-write
has a race window: two concurrent requests could both read LastValue=5, both compute 6, and both hand out
…-000006"*. **Counting rows is strictly worse than the read-then-write it was built to replace**, because a
soft-deleted or filtered row changes the count without changing the last number issued — which is why
`IgnoreQueryFilters()` was there, and why it still did not make the number right.

Across the whole backend the `Count() + 1` shape appeared **exactly twice**, and the generator is already used
at **52 call sites**. These were the two outliers, not a competing convention.

### ⚠ The document-number format changes, and that is the one user-visible effect

| | before | after |
|---|---|---|
| HR ticket | `TCK-000001` | `TCK-2026-000001` |
| ESS expense claim | `EXP-000001` | `EXP-2026-000001` |

**Prefix and width are unchanged** (`TCK`/`EXP`, six digits); the generator inserts the **calendar year**,
because its counter is per key *per year* — which is what gives it gapless numbering and a clean January
rollover. Stated here rather than buried: it is the format all 52 existing call sites already emit, so this
brings the two outliers onto the estate's convention, but a number a user has written down does change shape.
Existing rows are untouched.

### The translation, and which providers it covers

`ApplicationDbContext.SaveChangesAsync` and `SaveChanges` now turn a provider unique violation into
`UniqueConstraintViolationException`, and `GlobalExceptionHandler` maps it to a **409 with
`Title = "Record.DuplicateValue"` — sitting beside the `DbUpdateConcurrencyException` → `Record.ConcurrencyConflict`
branch that was already there. Both are raised below every handler, inside the save, where there is no
`Result` to return; joining that branch was the alternative to inventing a second mechanism for the same
kind of failure.

**EF Core exposes no portable "this was a unique violation" signal**, so the two arms are deliberately unlike
each other, and **both are covered**:

- **PostgreSQL — typed.** `PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }`. Npgsql is a
  real reference of the persistence project, so no string matching is involved.
- **SQLite — by type name and message.** `Microsoft.Data.Sqlite` is a **test-only** dependency that
  production deliberately does not reference; adding it to ship a type check would pull a second database
  driver into the deployed application to serve a test fixture. SQLite's wording (*"UNIQUE constraint
  failed"*) is fixed in its own C source and is not localised. HIS-223 met the same two-provider problem and
  chose a read over a caught exception precisely to avoid this; here there is nothing to read, so the honest
  option is to match and say so.

### Files

- `backend/src/Core/GreenLand.Application/Common/Models/UniqueConstraintViolationException.cs` (new)
- `backend/src/Infrastructure/GreenLand.Persistence/ApplicationDbContext.cs` — both save paths translated.
- `backend/src/Presentation/GreenLand.API/Middleware/GlobalExceptionHandler.cs` — the named 409.
- `backend/src/Core/GreenLand.Application/Features/Hr/Ess/Expenses/EssCreateMyExpenseClaimCommand.cs`,
  `…/Hr/ServiceDesk/Commands/CreateHrTicket/CreateHrTicketCommandHandler.cs`, and
  `…/Hr/Ess/ServiceDesk/EssSubmitTicketCommand.cs` (a third caller that constructs the ticket handler
  directly, so its constructor had to move too).
- `backend/tests/…/Common/Persistence/SaveChangesUniqueViolationTests.cs` (new, 5 tests) and
  `backend/tests/…/Features/Hr/ServiceDesk/HrTicketAndExpenseClaimNumberingTests.cs` (new, 3 tests).

**No migration**: both columns were already unique. The migration folder is **unchanged at 455,205 lines
across 15 files**. The four `Max() + 1` version-number sites are untouched — they are per-parent version
numbers over a loaded collection, a different thing — and so is Billing's Guid-derived scheme, which is
collision-free by construction.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the four-clause filter → **49 passed, 0
failed, 0 skipped** (41 before). **The translation was seen red before it was trusted**: against the pre-fix
save path **3 of the 5** new translation tests fail with *"Exception type was not an exact match"*, and the
two controls — a foreign-key failure, and a save with no duplicate — pass either way, which is what makes
them controls.

## HIS-218 · A batch that has fallen below minimum shelf life now says so · 2026-09-25

**Stock was being quietly refused at pick time and nobody was told.** `PickLotSuggestionService` declines a
batch below the configured minimum shelf life with `LotIneligibilityReason.BelowMinimumShelfLife` — and the
alert that exists to prompt somebody to rotate, redistribute or dispose of it **never fired**, so the stock
sat until it expired.

### One event of forty-six, wired end to end with no first link

`MinimumShelfLifeViolationDetectedDomainEvent` was **the only one** of the 46 inventory domain events wired to
the outbox with **no raise site anywhere**. Everything downstream already existed: `AlertCatalog` carries the
entry (*"Batch below minimum shelf life"*, deep link `/inventory/expiring-stock`),
`InventoryIntegrationEnvelopes` registers the envelope builder, and `MinimumShelfLifeViolationToOutboxHandler`
subscribes and publishes. **So an administrator could configure an alert rule for something that could not
occur, and the rules page offered it.**

### Raised from a sweep, and the sibling decided that

`PickLotSuggestionService` is a **query**: raising from a read path would fire an alert every time somebody
merely looked at pick candidates — the noise `AlertCatalog` itself warns against (*"an alert stream nobody
reads, which is the same as no alerts at all but noisier"*). Falling below a minimum is a fact about the batch
and the clock rather than about any transaction, which makes `SweepStockExpiryCommand` next door the exact
analogue — and it had already solved this, down to firing on the **crossing** rather than inside the window.

Three things the analogue did not supply, worked out here:

- **The crossing day is `required - 1`**, because the pick-time test is `remaining < required`. A batch at
  exactly the minimum is still pickable, so alerting there would report one nobody is refusing.
- **The horizon comes from the policies**, not a fixed 90 days. A 180-day minimum crosses at 179, which the
  sibling's largest threshold would never reach.
- **The sweep walks balances, not lots**, because the requirement depends on the warehouse the stock sits in —
  the same batch can be inside one site's minimum and outside another's — and it reuses
  `PickLotSuggestionService`'s specificity resolution so **the alert agrees with the refusal** about which
  policy applies.

**One honest limit, recorded in a test rather than glossed:** idempotence is per *day*, exactly as the expiry
sibling's is. Two sweeps in one day each see the same crossing, and the hosted service ticks hourly. The
alternative is a stored "already alerted" flag, which is the second source of truth HIS-210 and HIS-211 both
argued against.

### Files

- `backend/src/Core/GreenLand.Domain/Entities/Inventory/StockLot.cs` — `RaiseMinimumShelfLifeViolation`.
- `backend/src/Core/GreenLand.Application/Features/Inventory/Expiry/SweepMinimumShelfLifeCommand.cs` (new)
- `backend/src/Presentation/GreenLand.API/Services/StockExpiryHostedService.cs` — the sweep rides the same
  hourly tick, in its own `try/catch` and **without touching the heartbeat**, which names the expiry job and
  whose health check owns that cadence (HIS-165).
- `backend/tests/.../Features/Inventory/Expiry/MinimumShelfLifeSweepTests.cs` (new, 16 tests) and
  `MinimumShelfLifeSweepOutboxTests.cs` (new, 2 tests).
- `backend/tests/.../Features/Inventory/InventoryAuditCoverageTests.cs` — the new command joins the
  system-dispatched allow-list, with its reason.

Untouched, as the task directed: the catalogue entry, the envelope and the outbox handler (all already
correct), `BlockBelowMinimumShelfLife` and the pick-time refusal — **this task adds the telling, not a new
refusal**, and a test pins that. No migration.

### Two things the verification caught, both worth stating

**The area filter caught a guard this change broke.** `InventoryAuditCoverageTests` exempts system-dispatched
commands by a hard-coded **name list**, not by the interface, so the new command made it red. It is listed now
with its reason, and the guard's own third assertion verifies the listed command really does implement
`ISystemDispatchedRequest`.

**And the mutation proved the first sixteen tests hollow.** Commenting out the raise left **all sixteen
green**: they assert the sweep's return *count*, and the two payload tests call the domain method directly,
bypassing the sweep. **Nothing watched the sweep produce the event** — which is the exact defect shape this
task fixes. The sibling `StockExpirySweepTests` has the same weakness, and copying the pattern to hand
copied the hole. So `MinimumShelfLifeSweepOutboxTests` wires the real chain and asserts an **outbox row**,
which is what acceptance (b) asks for and what the mutation now kills.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the area filter → **1,445 passed, 0
failed, 0 skipped** (API 1, Domain 428, Application 1,016; 24 m 46 s), **1,427 before**. **Checked by
mutation**: disabling the raise fails the outbox test.

## HIS-219 · The palette stops disclosing another facility's patients · 2026-09-25

**A pharmacist without the cross-facility permission got a command palette whose ORDERS were correctly
narrowed to their facility and whose PATIENTS were not.** Typing three letters returned the names and MRNs
of patients whose only pharmacy order was at another facility.

### The feature promised this in its own class comment

*"Facility-scoped through the module's own cross-facility permission so **a restricted storekeeper's palette
is as narrow as their lists**."* And the scope is a real server-side control, not a client hint:
`SearchController` never accepts a facility from the caller, so `GlobalSearchQuery.FacilityId` is set by
the pipeline from the user's permissions and handed to every provider.

Eight providers receive it. `PharmacyOrderSearchProvider` narrows correctly.
`PatientMedicationProfileSearchProvider`, **seventy lines below in the same file**, kept any patient for whom
**any** pharmacy order existed anywhere — an unscoped existence check over every facility's orders.

### Confidentiality was never the missing control, which is why this survived HIS-176

That redaction worked throughout: a restricted patient came back as a placeholder. But **confidentiality level
and facility are different axes**, and an ordinary patient at another facility was disclosed in full. Both
controls now apply independently, and two tests pin the composition — a confidential patient at the caller's
own facility is still **redacted rather than filtered**, and one at another facility is **filtered**, so not
even a placeholder appears to confirm that somebody matching the term exists elsewhere.

### The fix reuses the sibling's expression rather than inventing a second convention

Warehouse to facility, exactly as `PharmacyOrderSearchProvider` does it — **including keeping an order whose
`PharmacyLocationId` is null.** A verified order not yet routed to a location belongs to no facility, and
dropping those would hide unrouted work from everybody rather than narrow anything; the file's own header
already records that reading as deliberate (*"unrouted orders visible everywhere — the same reading as the
queue board"*). The facility clause is composed **once** onto the order set and used inside the existence
check, so the scoped and unscoped paths cannot drift apart. **Two providers answering the same question
differently is how the palette came to disagree with itself.**

### Files

- `backend/src/Core/GreenLand.Application/Features/Search/PharmacySearchProviders.cs`
- `backend/tests/GreenLand.Application.Tests/Features/Shared/GlobalSearchPatientFacilityScopeTests.cs` (new, 7
  tests)

Untouched: HIS-176's redaction and its no-audit-per-keystroke decision, `PharmacyOrderSearchProvider`, and
the three catalogue providers — `Item`, `Supplier` and `MedicationConcept` **carry no `FacilityId` at
all**, so there is nothing for them to narrow by and ignoring the parameter is correct. No migration.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the area filter → **39 passed, 0 failed, 0
skipped** (32 before). **Seen red before it was trusted**: against the pre-fix provider **3 of the 7** new
tests fail, including the two-axis case where a confidential patient at another facility was merely redacted
instead of filtered.

## HIS-216 · A newborn can be linked to its own patient chart · 2026-09-25

**After a birth, the delivery record's newborn entry could not be tied to the baby's own patient chart.**
Nobody reading the delivery could navigate to the baby's record, and nobody auditing the baby's record could
reach the delivery that produced it.

### The asymmetry: the read side reported a field the write side had no way to fill

`NewbornRecord.LinkNewbornChart` is the **only** writer of `NewbornPatientId`, and it had **zero callers**
in `src` and `tests`. The factory beside it does not set the field either — it takes birth order, sex,
outcome, weights, three Apgar scores, resuscitation and notes, and nothing else. There was no link command
anywhere, and `NewbornInput` has no patient-id parameter.

**But the field is read**, which is what made this user-visible rather than dead code: it sits on
`NewbornDto` and is projected into every delivery response. **So every delivery reported a newborn-chart
link that was permanently `null`.**

### The fix follows the entity's design rather than changing it

A command and an endpoint, **not a parameter on `RecordDeliveryCommand`**. The entity is what settles that:
`LinkNewbornChart` is deliberately separate from the factory and guards with *"This newborn is already linked
to a patient chart"*, which says the link is meant to happen **later**. A baby is registered as a patient
*after* the delivery is recorded, so requiring the chart at the moment of delivery would be the wrong order —
and most newborns are legitimately unlinked at any given moment, which is why `null` stays a correct answer
rather than a gap.

**The handler adds one check the entity cannot make: the chart has to exist.** `NewbornPatientId` carries **no
foreign key**, so nothing at the database level would stop a dangling id — and a link pointing at no chart is
this same defect one step along, a field the response reports and nobody can follow. Both of the entity's own
refusals (an empty id, an already-linked newborn) keep their own messages.

### Files

- `backend/src/Core/GreenLand.Application/Features/Emr/PregnancyRecords/LaborAndDeliveryFeature.cs` —
  `LinkNewbornChartCommand` and its handler.
- `backend/src/Presentation/GreenLand.API/Controllers/Emr/PregnancyRecordsController.cs` —
  `PUT newborns/{newbornId:guid}/chart`.
- `backend/tests/GreenLand.Application.Tests/Features/Emr/PregnancyRecords/LaborAndDeliveryNewbornChartTests.cs`
  (new, 7 tests)

**Nothing creates the newborn's patient record** — that is the existing registration flow and this task must
not duplicate it. The entity, the Apgar validation and `CancelLabor` are untouched. No migration.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **21 passed, 0 failed,
0 skipped** (14 before). **Checked by mutation**: disabling the `LinkNewbornChart` call fails **3 of the 7**
new tests — including the twins case, where one baby being registered must not tie the other to the same
chart. Two guards were also run unasked, because this task adds a route and a permission-gated command: the
HIS-221 route-convention guard (**2 passed**) and HIS-202's permission-code guard (**9 of 10**, the one
failure being the standing `FacilityScopeCoverageTests` escalation, which names two unrelated inventory
queries).

## HIS-215 · The permission guard reaches past the assembly boundary that bounded it · 2026-09-25

HIS-202 shipped a reflection guard asserting that **every permission code a request demands is one the
seeder creates** — a code no seed row creates can be granted to nobody, so everything gated on it is refused
for every user while looking like a working policy.

**Its reach was decided by an assembly attribute, and nothing failed when new code fell outside it.**
`IdentitySeeder`'s catalogue is `internal` and `InternalsVisibleTo` named only
`GreenLand.Application.Tests`. `HangfireDashboardAuthorizationFilter` lives in `GreenLand.API`, so its
permission was outside the guard **by construction**.

### The evidence was a comment where an assertion belonged

HIS-203, which wrote that filter, could only check the catalogue **by hand**. It left
*"Verified by hand instead — IdentitySeeder.cs:56 creates admin:audit:read"*, and **renamed its own test from
`ThePermissionItGatesOn_Exists` to `…_IsPinned`** rather than let the stronger name stand over a weaker
assertion. That honesty is what made this findable.

### What changed

`GreenLand.API.Tests` joins the `InternalsVisibleTo` list. **The position the original comment argues —
internal beats public, "widening the API so a test can read a constant is the wrong trade" — is not
disputed and is kept**; the list was simply one name short of the projects that legitimately need it, and a
reviewable list of friend assemblies is a better record of that than a public surface.

Then the guard is extended rather than the one constant patched:
`ApiPermissionConstantSeedingTests.EveryPermissionConstantInTheApiAssembly_IsCreatedBySeeder` reflects over
`GreenLand.API` for static string members whose name contains *Permission* and asserts each value is in the
catalogue — so **the next such constant is covered without anyone remembering to cover it**. And the pinning
test gets its stronger half back: it now pins the literal **and** asserts the catalogue contains it, which
are two different claims worth keeping separately.

**The guard names its own blind spot**, in the shape HIS-206 established: it finds constants by member name,
not by sweeping every string literal for colon-shaped values — that would flag cache keys, media types and
claim URIs as broken permissions, and a guard that cries wolf gets deleted. A code hidden in a differently
named constant passes unseen, and a population assertion keeps that narrowness from becoming emptiness.

### Files

- `backend/src/Infrastructure/GreenLand.Persistence/GreenLand.Persistence.csproj` — the second friend assembly.
- `backend/src/Infrastructure/GreenLand.Persistence/Seed/IdentitySeeder.cs` — `RetiredPermissionCodes`
  becomes `internal` rather than `private`, for consistency with the two arrays beside it: a retirement
  list only the seeder can see is the one piece of the catalogue no guard could ever assert against.
- `backend/tests/GreenLand.API.Tests/Configuration/ApiPermissionConstantSeedingTests.cs` (new, 4 tests)
- `backend/tests/GreenLand.API.Tests/Middleware/HangfireDashboardAuthorizationTests.cs` — the pinning test
  regains the assertion its original name claimed.

Nothing about the permission itself, the filter's logic or what the seeder grants is touched. No migration.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the API filter → **10 passed, 0 failed, 0
skipped** (6 before). **The guard was seen red before it was trusted**: pointing the constant at
`admin:jobs:does-not-exist` fails **3 of the 10**, the general guard naming both the code and the member —
*"admin:jobs:does-not-exist (declared by GreenLand.API.Middleware.HangfireDashboardAuthorizationFilter.
RequiredPermission)"* — then restored byte-identical. HIS-202's own coverage is **unchanged, 5 passed**. The
seeder's other consumers were re-run too (**34 passed**) because this task touched that file.

## HIS-212 · Two of seven stored expiry twins get a sweep, and the other three are told why not · 2026-09-25

`MarkExpired` is declared on **seven** entities and exactly one had an automatic caller. **The tempting fix
is five more jobs. Two were right, and three would have been wrong — one of them dangerously so.**

The question that decides it is narrower than "is there a stored twin of a date condition": **does anything
*query* the stored value — and a query on its complement counts.** A `Where(x => x.Status == Active)` asks
that question just as much as `== Expired` does, and counting occurrences of the `Expired` member will
never show it.

### The two that earned a sweep

**A lapsed work permit stopped reading as `Active`.** `GetDataQualityDashboard` counts employees who have
**no** current authorization with `Status == Active`, as a compliance finding — so while a lapsed permit kept
reading `Active`, **that check silently passed for someone whose right to work had expired**, which is the one
thing it exists to catch. And nothing downstream is harmed by the flip: `RenewWorkAuthorization` already
accepts a prior authorization that is `Active or Expired`, and both expiring-soon reads bound by a forward
date window.

**An offer past its expiry date could still be accepted.** `Offer.ExpiryDate` was validated on creation and
then **never compared to a date anywhere** — carried into DTOs and displayed, read as a rule by nothing —
while `AcceptOfferCommandHandler` gates on `Status == Sent` alone. **And the domain requires the expiry
date to fall on or after the joining date**, so an expired offer is one whose intended *start date* has also
passed: accepting it would hire somebody with a start date in the past.

One sweep fixes several things at once, because once the status moves the existing `Status == Sent` guards in
`AcceptOffer`, `DeclineOffer`, `ReviseOffer` and `WithdrawOffer` all start giving the right answer with
no change to any of them, and the recruitment-analytics response rate stops counting an offer nobody ever
answered as still open.

### The three that did not, for three different reasons

**`EmploymentContract` — a sweep here would stop somebody's pay.** `GetDataQualityDashboard`'s own doc
comment calls a contract past its `EndDate` that is still `Active` *"a real data-integrity smell … a
contract that has already lapsed **without anyone updating its status**"* — the status is meant to be advanced
by a person, and that dashboard exists to find the ones nobody has acted on. **An automatic sweep would empty
the check by construction** and the HR officer would never learn the contract had lapsed. Worse:
`PayrollCalculationRunner` reads `Status == ContractStatus.Active` to find the contract whose `BaseSalary`
it pays.

**`PrivilegeHistory` — the sweep was written and then deleted, because it could never match a row.**
`IPhysicianClinicalStatusProvider`'s doc comment reads like a specification for one: *"an Active grant whose
EffectiveTo has already passed is reported as Expired — nothing in this codebase yet flips that status
automatically via a background job (see PrivilegeHistory.MarkExpired, which is currently dead: no command
calls it)"*. But `EffectiveTo` is written by **exactly two methods, `Revoke` and `MarkExpired`, and both
are terminal.** `Create` takes no end date and the only production creator cannot supply one, so **for every
grant that is Active or Suspended, `EffectiveTo` is necessarily null** — and the read-time workaround that
comment describes can never fire either. The real gap is that a clinical privilege has no expiry at all,
which is a re-credentialing decision rather than anything a sweep can fix.

**`SupplierQuotation` — the read-time approach is already fully adopted.** The status is never *compared*
anywhere in production outside its own entity, only projected to a string for display. What consumers read is
`IsExpiredAsOf`, which has four production callers including the procurement wizard, where it **excludes
expired quotations from award candidates**. A job would change a column nothing reads.

### Files

- `backend/src/Core/GreenLand.Application/Features/Hr/WorkAuthorizations/Jobs/WorkAuthorizationExpiryJob.cs` (new)
- `backend/src/Core/GreenLand.Application/Features/Hr/Offers/Jobs/OfferExpiryJob.cs` (new)
- `backend/src/Core/GreenLand.Application/DependencyInjection.cs`, `backend/src/Presentation/GreenLand.API/Program.cs`
  — two `Cron.Daily()` registrations, daily because each window closes on a date boundary.
- `backend/tests/GreenLand.Application.Tests/Features/Hr/Jobs/StoredExpiryTwinTests.cs` (new, 14 tests)

Both jobs are ported from `ComplianceExceptionExpiryJob`, the estate's worked example — one bounded query,
one save, a count in the log and a `try/catch` so a sweep failure never takes the host down. **The three
refusals each have an executable test** (`NoJob_…`) asserting the fact the decision rests on, so a later
reader cannot conclude that three jobs were simply forgotten. The read-time workaround in
`PhysicianClinicalStatusProvider` is untouched. No migration.

Verified with **the whole suite, not a filter** — the task widened its own Verify for this reason, citing
HIS-208, whose 245-test filtered run passed with a regression in place. `dotnet build GreenLand.slnx -c
Release` → **0 errors**; `dotnet test --no-build -c Release` → **5,210 passed, 2 failed, 0 skipped** of
5,212 (54 m 12 s). Neither failure is from this task: one is the standing `FacilityScopeCoverageTests`
escalation, and the other is a HIS-221 plan-table row the run caught and which is repaired in the next commit.
Filters: `FullyQualifiedName~Expir` → **106 passed** (92 before); the new file → **14**, of which a mutation
disabling both `MarkExpired` calls kills **5**.

## HIS-213 · A termination date is when the person left, not when their record was last edited · 2026-09-25

**Any later edit to a terminated employee's record moved their reported termination date to the edit date.**
A name correction, a document upload, a bulk touch by a migration — the Terminations listing showed the wrong
date, period filters put the leaver in the wrong month, and attrition rates moved when nothing about the
employment had changed.

**And it failed in one direction only, which is what made it hard to notice.** `UpdatedAt` can only ever
move *later*, so leavers slowly migrated into recent periods and turnover looked more recent than it was. A
report that is wrong in one direction does not look broken. **It looks like a trend.**

### The code said so about itself, and the precondition had been met

`GetEmployeeReportQueryHandler` documented that Terminations *"uses `AuditableEntity.UpdatedAt` as the
termination-date signal **since no dedicated termination-date field exists yet** (Offboarding is a later
phase, per the roadmap)"*, and `WorkforcePlanningCalculator` repeated it — *"the only termination-date
signal this build records"*.

**The Offboarding module ships**, 64 files of it, and `OffboardingCase` carries exactly the missing field:
`LastWorkingDate`. The assumption had an expiry date and nothing checked it.

### The fallback, and why it falls back rather than excluding

Employees terminated before Offboarding existed have **no `OffboardingCase` row**, so the proxy cannot
simply be deleted. `TerminationDateOf` takes `LastWorkingDate` when there is one and the audit column
only otherwise.

**Excluding them instead would change the *number* of terminations, not just their dates** — turnover would
fall, the listing would lose its whole history, and neither change would look like an error. An approximate
date for a real leaver is a smaller lie than no leaver at all, and the column is already labelled *"Terminated
Around"*, which is honest about exactly that row.

**One honest limitation, named rather than left to be discovered:** `UpdatedAt` is null until a row is
modified at least once, so a legacy leaver with no case *and* no edit since creation still has no signal and is
left out — **exactly as before**, since the previous filter also required `UpdatedAt is not null`. A test
states that.

### Files

- `backend/src/Core/GreenLand.Application/Features/Hr/Reports/Queries/GetEmployeeReport/GetEmployeeReportQueryHandler.cs`
- `backend/src/Core/GreenLand.Application/Features/Hr/WorkforcePlanning/WorkforcePlanningCalculator.cs`
- `backend/tests/GreenLand.Application.Tests/Features/Hr/Reports/EmployeeReportTerminationDateTests.cs` (new,
  10 tests — **first coverage of either the Terminations report or the turnover calculation**, which is why
  this survived)

**Both comments are corrected in the same change**, because leaving them would re-seed the belief that the
field does not exist — and a third file, `TurnoverAnalyticsCalculator`, turns out to have the same defect and
is recorded as a follow-up rather than changed here (see the LOG: the task looked for it under
`PredictiveAnalytics`, which is not where it lives).

**No migration.** `OffboardingCase.LastWorkingDate` already exists, is already mapped, and
`OffboardingCases.EmployeeId` is already indexed — so the schema needed nothing. The migration folder stands
at **455,205 lines across 15 files, unchanged**, and the squash trigger is **not** crossed by this task.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **21 passed, 0
failed, 0 skipped** (11 before). **The defect is asserted directly**: against the pre-change code **7 of the 10**
new tests fail, including *"Expected: 3/20/2026"* against the edit date, and *"the leaver was not counted in
their own period (rate 0)"*.

## HIS-211 · Stock cannot be consigned under an agreement whose term has ended · 2026-09-25

**Supplier-owned stock could be accepted onto the hospital's shelves under a contract that had ended** —
which is the one thing a consignment agreement exists to get right, because this is the arrangement where
*possession and ownership come apart*.

### Status alone was never enough, and that is the whole point

`ConsignmentAgreementStatus.Expired` exists and **nothing writes it.** Its only two occurrences in the
codebase are *reads* — in `AddLine` and `RemoveLine`, both `if (Status is Terminated or Expired)` — so
those guards can only ever trip on `Terminated`. **There is no `Expire()` transition on the entity at
all**, and `Activate` accepts only `Draft` or `Suspended`. So an agreement past its `EffectiveTo`
stays `Active` for ever, and two places decided "can this take stock?" on status alone:

1. **the consign-stock path** — checked `Status != Active` and then called `lot.MarkConsigned(...)`;
2. **the VMI replenishment report** — filtered `Status == Active && Model == VendorManagedInventory` with no
   date bound, so it proposed ordering against ended agreements.

### The correct predicate was already written, with zero callers

`ConsignmentAgreement.AcceptsDeliveriesOn(DateOnly)` is exactly right —
`Status == Active && date >= EffectiveFrom && (EffectiveTo is null || date <= EffectiveTo)` — and documented
*"True when the agreement can take new consigned deliveries on the given date."* **It had no callers in
`src` or `tests`.** It now has a production one.

**Both checks are kept on the consign path, in order, and that is deliberate.** A suspended agreement and
an expired one are different problems with different remedies, so the status refusal keeps its own message
and code (`Consignment.NotActive`) and the new one is `Consignment.OutsideTerm`, naming the date asked
for and the term that was in force. Folding them together would have told a storekeeper only that the
answer is no.

**The query inlines the same rule rather than calling it**, because the method is on the entity and EF
cannot translate it — and loading every Active VMI agreement to filter in memory would trade a wrong answer
for a slow one. The three inlined clauses are the method's three clauses in its order, and a test compares
the two over five dates either side of both boundaries, so the copy cannot quietly drift.

### What this deliberately does NOT do

No `Expire()` transition and no sweep. With both reads date-bounded, the stored `Expired` member stays an
unused vestige, which is harmless — and **introducing a second source of truth for "has the term ended" is
the very failure this task exists to prevent.** The date is the authority, exactly as HIS-210 settled it for
prescriptions.

### Files

- `backend/src/Core/GreenLand.Application/Features/Inventory/Consignment/ConsignmentFeature.cs` — the term
  check on `MarkLotConsignedCommandHandler`, the date bound on `GetConsignmentReplenishmentQueryHandler`;
  both gained `IDateTimeProvider`.
- `backend/tests/GreenLand.Application.Tests/Features/Inventory/Consignment/ConsignmentTermTests.cs` (new, 10
  tests, on a **fixed** clock — the file next door uses `FakeDateTimeProvider`, which returns the real
  current time, and a boundary test written against the real date changes its own meaning every day).
- `backend/tests/.../Consignment/ConsignmentTests.cs` — four constructor call sites take the clock.

No migration, no entity change, no new status. `AddLine`/`RemoveLine` are untouched: their guards are
about editing an agreement rather than accepting stock under it.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **36 passed, 0
failed, 0 skipped** (26 before). **Checked by mutation**: removing both date bounds fails **3 of the 10** new
tests — the three that assert the new refusals, while the seven controls and boundaries pass either way by
design, which is what makes them controls. Restored and re-run green.

## HIS-223 · The same inventory cost cannot reach the general ledger twice · 2026-09-25

**A crash between two saves posted a duplicate into a hospital's general ledger.**
`InventoryCostToJournalHandler` commits its journal entry in one transaction and marks the inbox row in a
*separate* save — a seam its own doc comment explains and defends. A crash, kill or cancelled token between
the two left the posting made and the message unmarked, and a re-drive posted it again.

**And the duplicate was invisible by eye.** The description is `"Inventory {direction}: item {ItemId}"`,
identical for the same item moving the same way on the same day, so the second entry looked exactly like a
legitimate one and surfaced at reconciliation weeks later rather than at the time.

### The key was already there

HIS-182 moved this handler onto `CreateSystemJournalEntryCommand` and passed `SourceId: message.EventId` —
the outbox event id, a natural idempotency key, **stored on every system-derived entry**. And
`JournalEntryConfiguration` indexed the pair: `HasIndex(e => new { e.SourceType, e.SourceId })`.

**Indexed, not unique**, in a file whose previous line is `HasIndex(e => e.Number).IsUnique()`. So the
duplicate was **detectable after the fact and not prevented** — the worst of the three states, because the
index makes it look handled.

### The filter has two clauses, and the second one is why this was not a one-line change

`SourceType IS NOT NULL` spelled out rather than leaning on NULL semantics: PostgreSQL permits repeated
NULLs in a unique index, so `IsUnique()` alone would happen to work, but *"any number of hand-written
entries are allowed because of how this provider treats NULL"* is a rule nobody can read off the line.

`ReversalOfJournalEntryId IS NULL` because **a reversal deliberately reuses the original's source
reference.** `JournalEntry.CreateReversal` copies `original.SourceType` and `original.SourceId` — spec
§158 wants the reversing entry traceable to the same business document — so an original and its reversal
legitimately share the pair. The first version of this constraint omitted that clause and **broke cancelling
a supplier payment, a customer payment, a credit note and a debit note.** Those four handlers have tests, and
the tests are what caught it.

So what is enforced is **at most one *original* posting per source**, which is the rule that actually stops a
double post. A test now states that shape where the reasoning lives, rather than leaving it to four cancel
tests in four other folders.

### The handler, and the one path a duplicate must not take

`CreateSystemJournalEntryCommandHandler` now refuses a source reference it has already used, with a **named**
error — `JournalEntry.DuplicateSourceReference` — and `InventoryCostToJournalHandler` treats that one
refusal as *"already posted, mark the message done"*.

**The naming matters.** The existing failure path deliberately does **not** mark the message, so a genuine
rejection stays re-drivable; a duplicate taking that path would be refused and re-driven forever and never
marked. The duplicate branch therefore sits in front of it, and a test asserts a genuine rejection is still
not marked.

Checked with a read rather than by catching the constraint, for two reasons: it answers with something the
caller can act on instead of a `DbUpdateException` that would leave the refused entry tracked as `Added`
and break the caller's *next* save; and it costs one read on an index that is now unique. **The index remains
the real guarantee** — the read cannot close the race between two dispatchers, and is not trying to.

### Files

- `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Billing/JournalEntryConfiguration.cs`
- `backend/src/Core/GreenLand.Application/Features/Billing/JournalEntries/Commands/CreateSystemJournalEntry/CreateSystemJournalEntryCommandHandler.cs`
- `backend/src/Core/GreenLand.Application/Features/Billing/InventoryPosting/InventoryCostToJournalHandler.cs`
- `backend/tests/GreenLand.Application.Tests/Features/Billing/InventoryPosting/InventoryCostToJournalIdempotencyTests.cs` (new, 8 tests)

**Migration:** `20260925003458_JournalEntrySourceReferenceUnique` — drops the plain index and recreates it
unique and filtered, with a `Down` that restores the plain one. **Migration folder: 403,218 → 455,205 lines
across 13 → 15 files (+51,987), 75.9 % of the 600,000 budget, headroom 144,795. The next migration crosses
the 500,000 squash trigger** — HIS-173's routine is the reference.

**The two-transaction seam is deliberately left open.** The doc comment explaining why the save must be
separate is sound; this change makes the seam **harmless** rather than closing it.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **124 passed, 0
failed, 0 skipped** (116 before). **The tests were seen red first**: against the pre-change tree three fail,
the sharpest being *"Assert.Single() Failure: The collection contained 2 items"* on the re-drive — two journal
entries for one inventory movement, which is the defect itself.

## HIS-222 · Every employee can reach their own workflow inbox · 2026-09-25

**An employee could not list their pending approvals, decide one, claim a task, complete it, comment on it,
or delegate.** The two roles every employee with a linked account receives — `Employee` and `Manager` —
granted `hr:workflows:access`, declared as *"decide workflow steps assigned to you, delegate your approvals,
and view your pending approvals"*. **That code was enforced nowhere.** Every capability it described is
enforced on `workflow:*`, and **no seeded role granted a single one of those** — the only role holding any
`workflow:*` code at all was Technical Administrator, and it gets the two *definition-authoring* codes.

**This was a lockout, not an escalation.** Nobody gained anything they should not have. But the workflow
engine's entire human-task surface was unreachable for every non-administrator — precisely the audience it
was built for. The `hr-payroll-run-approval` definition resolves its maker/checker stages to real payroll
staff, and those staff could not act on what was assigned to them. An administrator, who holds every code by
construction, saw a working inbox and nobody else did.

### Why nothing caught it

**Declared, granted and enforced are three registries, and only the first two were ever compared.**
`hr:workflows:access` *was* in the catalogue, so the grant referenced a declared code, the role seeded
cleanly, the permissions list rendered it, and an administrator reading the role editor saw a plausible
sentence describing exactly the capability the user did not have. The failure was **a namespace migration
that updated enforcement and left the grants behind.**

So the fix ships the third comparison: a test asserting **every code in every `BaselineRoles` entry is
referenced somewhere outside the seeder** — 296 grants across 24 roles, checked against 6,900-odd backend and
frontend source files. **The frontend has to be in scope, and that is a finding rather than a convenience:**
the `module:*` codes are enforced by Angular route guards and by nothing in the backend at all, so a
backend-only search would report five false lockouts and bury the one real one.

### Retiring a code is not the same as deleting a line

`IdentitySeeder` only ever **adds** what is missing, so dropping the two entries from `HrPermissions`
would change nothing for any database a previous startup had touched: the rows would stay, and so would every
`RolePermissions` link — **a code granted by a role and findable in no catalogue, which is worse than the
promise it replaced.**

So retirement is explicit, following the `IsRestrictedFromAdministrator` self-correction the seeder already
uses. Role links go **first** (the permission is the principal end of the many-to-many), across **every** role
and not only the seeded ones, because the role editor can grant any catalogue code to a role an administrator
invented. Five tests cover it against the in-memory fixture, including a bespoke role and a double re-seed.

### Files

- `backend/src/Infrastructure/GreenLand.Persistence/Seed/IdentitySeeder.cs` — the two baseline roles now grant
  `workflow:tasks:read`, `workflow:tasks:act`, `workflow:delegations:manage` and
  `workflow:notifications:read`; `hr:workflows:manage` and `hr:workflows:access` leave the catalogue; a
  `RetiredPermissionCodes` list and an idempotent removal block.
- `backend/tests/GreenLand.Application.Tests/Features/Roles/IdentitySeederGrantCoverageTests.cs` (new, 3 tests)
- `backend/tests/GreenLand.Application.Tests/Features/Roles/IdentitySeederRetiredPermissionsTests.cs` (new, 5 tests)

**Deliberately not granted:** `workflow:instances:*` and any `definitions` code. Those are authoring and
administrative — starting or cancelling an instance, publishing a definition — and the retired code never
claimed them. A test asserts their absence, so "self-service" does not quietly widen later.

**No migration**: the `Permissions` and `RolePermissions` rows are seed data, reconciled at startup.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's two-sided filter → **177
passed, 0 failed, 0 skipped** (169 before — the eight new tests are the whole delta). **The coverage test was
seen red before it was trusted**: against the pre-fix seeder it fails with *"Employee grants
hr:workflows:access / Manager grants hr:workflows:access"*, naming both roles and the code.

## HIS-221 · Seventeen pharmacy controllers answer at the URL their clients actually call · 2026-09-25

**126 endpoints were unreachable.** Every HIS frontend sends `api/v1` — **8 of 8 environment files, one
value** — and `nginx.conf` proxies `/api/` with **no rewrite**, so the path arrives at the API unchanged.
Seventeen pharmacy controllers were routed `api/pharmacy/...` with no version segment. Their calls **404'd**.

### Why 19 edits were not the whole fix

**This was not drift.** The two shapes interleave by creation date — a versioned and an unversioned
controller written by the same hand on the same day — so each template was inherited from **whichever
sibling file was copied**, not from a convention that changed at some point. Nothing stopped the next
pharmacy controller from picking the wrong parent.

So the change is 19 route templates **and** a convention test: every concrete `ControllerBase` in
`GreenLand.API` must carry a class-level `[Route]` beginning `api/v{version:apiVersion}/`, discovered by
**reflection over the assembly rather than a hard-coded list** — a list of the 313 controllers that exist
today cannot fail for the controller nobody has written yet, which is the only failure worth catching. A
population floor (`>= 290`) stops a broken selector turning the assertion into a no-op over an empty set,
and a companion test requires **exactly one** class-level `[Route]`, so the first check cannot silently skip
a second attribute.

**The direction was settled by evidence, not preference.** 1,655 routes, 240-odd pharmacy siblings and all
eight clients already use `api/v1`; moving the 17 is a 19-line change, moving the clients would be a
base-URL change across every app and every other module.

### Files

- 17 controllers under `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/` — **19 `[Route]`
  attributes, one line each** (`PharmacyGovernanceController` and `PharmacyReconciliationController` carry
  two apiece). Nothing else in those files changed: handlers, permissions, DTOs and validation are untouched.
- `backend/tests/GreenLand.API.Tests/Routing/RouteConventionTests.cs` (new, 2 tests)

No migration. No frontend change — **the clients were already correct** and must not move. No change to
`AddApiVersioning`. No `[ApiVersion]`/`[ApiVersionNeutral]` attributes introduced.

**No route collides**, re-checked after the edit because a collision is a startup failure rather than a test
failure: every `(verb, template)` pair was extracted from all 298 controller files — **2,004 actions,
2,004 distinct, 0 collisions**, and **0 actions left outside `api/v{version:apiVersion}/`**. Nothing else
referenced the old paths (**0** in `backend/tests`, **0** in `frontend`, **0** `.http` files).

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **1,166 passed, 0
failed, 0 skipped** (1,164 before — the two new tests are the whole delta). **The convention test was seen
red before it was trusted**: reverting one controller fails it with *"GreenLand.API.Controllers.Pharmacy.
PharmacyAttachmentsController -> api/pharmacy/attachments"*, naming the type and its template; restored and
re-run green.

## HIS-214 · The pharmacy-locations list and detail screens load · 2026-09-25

**Both endpoints returned a 500 on every request.** `GET /api/v{version}/pharmacy/locations` and
`GET .../locations/{id}` share one projection, and it did not translate, so neither screen has ever
shown a row. Nothing under `tests/` had executed either query — the only reason a defect this total
survived. Everything that touched pharmacy locations read the entity back instead.

### What the failure actually was

Not the warehouse join the original report named. The projection builds a **positional record**, and a
positional constructor compiles to a `NewExpression` whose `Members` collection is **null** — an
anonymous type's is not, which is why the same shape works everywhere it projects into one. EF has
nothing to bind a member access on the projected row back to, so the handlers' own
`OrderBy(l => l.FulfillmentPriority)` and `FirstOrDefault(l => l.Id == id)` — applied to the *result*
of the projection — failed to translate and took the whole query down with them.

The `(object)`-boxed join quoted in the report is EF's rendering of the expression tree inside the failure
message, not the cause. The join, the four `DefaultIfEmpty` left joins and the owned `PersonName` read
across one of them **all translate perfectly well on their own** — each was checked in isolation. A test
keeps the real cause executable: a one-table select into a positional record, no join in sight, fails
identically, and will start passing if a future EF learns the pushdown.

### The fix, which is a move rather than a rewrite

`Project` now takes the caller's already filtered and ordered `IQueryable<PharmacyLocation>`. Both
handlers put every `Where`, the ordering and the id lookup on the **entity**, and project **once, last**.

**The single-query shape is kept deliberately**, because the projection's doc comment gives the reason —
*"so a screen never has to fan out per row to name the warehouse it points at"* — and replacing the joins
with per-row lookups would have traded a broken screen for a slow one. Two tests hold that: the list
sends **one** SQL command at one row and still one at twenty, and the detail screen sends one.

### Files

- `backend/src/Core/GreenLand.Application/Features/Pharmacy/Locations/PharmacyLocationFeature.cs`
- `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/PharmacyLocationProjectionTests.cs` (new, 10 tests)

No migration, no DTO change, no change to `PharmacyRoutingService`. The three routing fields HIS-198 added
to the DTO simply start being reported now that the query runs. The left joins are asserted to still
behave: a location with no storage location and no responsible pharmacist comes back **with nulls rather
than disappearing**, which an inner join would have made look like success.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **27 passed, 0
failed, 0 skipped** (17 before). **Checked by mutation**: reverting the handler change fails **9 of the
10** new tests — the survivor is the one that documents the cause and is independent of the fix by
design.

## HIS-210 · An out-of-date prescription leaves the active list · 2026-09-25

**Dispensing was never affected, and this entry does not claim otherwise.** The refill gate is
**date-derived**: `OutpatientRefillRules.Evaluate` returns `RefillBlockReason.Expired` from
`today > validUntil` **before it looks at the status at all**. A prescription past its window already
could not be filled, and the pharmacist already saw the right sentence. **There was no patient-safety
hole here.**

### What was wrong

`OutpatientPrescription.Expire()` was the only writer of `OutpatientPrescriptionStatus.Expired` and
**nothing called it**. Two consequences, one of them visible to a pharmacist:

1. The active-prescriptions list filters the **stored status**, so a prescription stayed in it forever
   after its window closed — a list that grows without bound, showing entries guaranteed to refuse at
   the counter.
2. `Expired` was **unreachable in the database**. No row could hold it, so any query on it was empty by
   construction and `Cancel()`'s `Active or Expired` branch could only ever match `Active`.

### The sweep, ported rather than designed

`ExpireOutpatientPrescriptionsJob` is the shape of `ReleaseExpiredPharmacyReservationsJob` next door:
a Hangfire job registered in `Program.cs` and `DependencyInjection.cs`, one bounded query, one save, a
count in the log, and a `try/catch` so a sweep failure never takes the host down.

**Daily rather than hourly**, unlike the reservation sweep: a validity window closes on a date boundary,
so a shorter interval could not find anything the previous run missed.

Idempotent twice over — the query selects only closed-window `Active` rows, and `Expire()` keeps its own
`if (Status is Active)` guard — so a second run changes nothing and a `Completed` or `Cancelled`
prescription is never touched.

### The read side too, and why that is not a second authority

The sweep alone leaves a gap: between the window closing at midnight and the job firing, a prescription
still reads `Active` and would still be listed as fillable. So the `OpenOnly` filter is now bounded by
`ValidUntil` as well as by status — the sibling estate's own answer, where a scheduled job advances the
stored value **and** the read reconciles what the job has not reached yet.

**This does not make the status a competing source of truth for whether a fill is allowed.** It makes
the *list* agree with the authority that already decides that: the date. A prescription excluded from
the list is exactly one the counter would have refused.

### Files

- `backend/src/Core/GreenLand.Application/Features/Pharmacy/Outpatient/ExpireOutpatientPrescriptionsJob.cs` (new)
- `backend/src/Core/GreenLand.Application/Features/Pharmacy/Outpatient/OutpatientPrescriptionFeature.cs` (the read bound)
- `backend/src/Core/GreenLand.Application/DependencyInjection.cs`, `backend/src/Presentation/GreenLand.API/Program.cs`
- `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/OutpatientPrescriptionExpirySweepTests.cs` (new, 8 tests)

The refill gate and everything in `DispenseFeature` are **untouched**, and a regression test asserts the
refill decision is still date-derived — a prescription past its window is refused as `Expired` *even while
its status is still* `Active`, which is the state every such prescription is in between the window closing
and the sweep running. No migration.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **21 passed, 0
failed, 0 skipped** (14 before this task). **Checked by mutation**: disabling the `Expire()` call fails **3
of the 8** new tests; restored and re-run green.

## HIS-209 · A pharmacy authorization can be withdrawn, and the record says who and why · 2026-09-25

`PharmacyAuthorizationRequest.Cancel` was written and had **zero callers** — so a request could never be
taken back. Meanwhile the same codebase has a dedicated cancel command for **twenty-odd** entities:
`Cheque`, `CustomerPayment`, `JournalEntry`, `Admission`, `ClinicalOrder`, `Encounter`,
`SurgeryCase`, `Referral` and the rest. **This was the one member of a uniform convention missing its
handler**, which is what makes it an oversight rather than a design choice.

### The obvious fix is wrong, and a test now says so permanently

`Return` and `Reject` both route through the private `Decide(…)`, which captures the actor and the
reason. Routing `Cancel` through it — the tidy-looking change — **throws on the main path**, because
`Decide` enforces spec §47:

```csharp
if (decidedByUserId is { } decider && decider == RequestedByUserId)
    throw new ArgumentException("The person who raised a request cannot decide it.", …);
```

**A withdrawal is exactly the case where the requester acts on their own request.** The fields are set
directly instead, and `TheRequesterCanWithdrawTheirOwnRequest_AndTheRecordSaysWhoAndWhy` is the standing
guard against somebody later "simplifying" it.

### Who may withdraw: the requester, and only the requester

The pharmacy requirements list `Cancelled` among the states an approval-sensitive record may reach, but
**say nothing about who may reach it** — so the answer is not available to read, and the narrow reading
is the safe one.

It is also the meaningful one: a reviewer who wants a request gone already has `Reject`, which records a
**decision**. Letting a reviewer withdraw instead would let a refusal be filed as though the requester had
thought better of it — two different clinical facts collapsed into one.

The permission is the existing `pharmacy:authorizations:request`: taking your own request back is part of
raising it, not a separate power, so **no new code was invented**. Holding the grant is not sufficient —
the handler also checks the caller *is* the requester.

### An already-decided request is refused, not quietly ignored

`Cancel` opened `if (IsDecided) return;` — a **silent no-op**. Withdrawing an approved authorization did
nothing, told nobody, and returned success.

**Changed to a refusal**, for two reasons. Every sibling in this codebase already throws on a terminal
status (`Cheque.Cancel`, `ClinicalOrder.Cancel`). And for a controlled-substance authorization, a
withdrawal that silently does not happen is the worst of the three possible answers: the caller believes
the request is gone while it is still live and still authorizing a dispense. A test asserts the approval
survives the refused withdrawal.

### Its own domain event

`PharmacyAuthorizationCancelledDomainEvent`, separate from `PharmacyAuthorizationDecidedDomainEvent`.
That one answers *"was it approved"* and listeners read `Approved` to act; a withdrawal has **no outcome**,
so folding it in as "not approved" would make a request the requester took back indistinguishable from one
a reviewer refused.

### Files

- `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/PharmacyAuthorizationRequest.cs`
- `backend/src/Core/GreenLand.Domain/Events/Pharmacy/PharmacyDomainEvents.cs` (the new event)
- `backend/src/Core/GreenLand.Application/Features/Pharmacy/Authorization/PharmacyAuthorizationFeature.cs`
- `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/PharmacyAuthorizationsController.cs` (`POST {id}/cancel`)
- `backend/tests/GreenLand.Application.Tests/Features/Workflow/PharmacyAuthorizationWorkflowIntegrationTests.cs` (7 added)

`Decide` and the §47 rule, `Return`/`Reject`/`Approve`, the emergency-override path and `IsDecided` are all
**untouched**. No migration — `DecidedByUserId` and `DecisionReason` already existed; only the path that
writes them on a withdrawal is new.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **23 passed, 0
failed, 0 skipped** (16 before this task). **Checked by mutation**: routing `Cancel` through `Decide` —
the exact "fix" the task warned against — fails **3 of the 7** new tests, starting with the requester path;
restored and re-run green.

## HIS-208 · A paged list returns every row exactly once · 2026-09-24

A page is `ORDER BY … OFFSET … LIMIT …`. When the ordering key is **not unique**, the database may break
ties differently between two requests — so a row on a page boundary can come back **twice**, or **never**.
Nothing errors and nothing is corrupted; a reader simply never sees a record that exists.

**`Name` was the sharpest exposure**: two employees or candidates sharing a name is ordinary, not exotic.

### What was actually there — the measurement, corrected twice

**91 files, 95 paged statements** (the block said 90/94). The split by spelling is the part that matters,
because it decides the edit:

| | files |
|---|---|
| query syntax (`orderby`) | **62** |
| method syntax (`.OrderBy(`) | **28** |
| neither | 1 |

**Sites changed: 89 ordering clauses across 81 files** — 58 query-syntax clauses, 31 method-syntax chains.
That is more than the block's 79 because several files hold more than one paged query, and fewer files than
statements for the same reason.

### The ordering is never in the paged statement

The idiom is `query = query.OrderBy(…);` in one statement and `.Skip(…)` in another, with the variable
typed `IQueryable<T>` — **so a tiebreaker cannot be appended at the `Skip`**, because `ThenBy` does not
exist on `IQueryable`. It has to go on the ordering statement, which is why a naive "insert before Skip"
rewrite would not even compile.

### Two rewrites that were wrong, caught before they shipped

**The left-join trap.** Taking "the nearest preceding `from`" as the row key picked up
`from d in dependentJoin.DefaultIfEmpty()` — a **nullable** left-join variable that is not the row key at
all. Reverted and redone against the *outermost* `from` of each query expression.

**Anonymous projections.** Six chains order over `new { Employee e, Position p, … }` shapes where `x.Id`
does not exist. The compiler found all six; each now names the driving entity inside the projection
(`x.e.Id`, `x.Account.Id`, `x.CostCenter.Id`, `x.Facility.Id`), and one that is genuinely a **pair**
ends `ThenBy(EmployeeId).ThenBy(CourseId)` because neither id alone identifies the row.

**One over-reach, reverted**: the transformer tiebroke a notification *badge* summary that is not paged at
all. Out of scope, so it was put back.

### `ReportRowBuilder` — the premise was wrong, and the correction matters

It was reported as paging with no ordering, *"so PostgreSQL can repeat or omit rows outright"*. **It does
not page a query.** `Paginate` takes an `IEnumerable`, calls `data.ToList()`, and pages a `List<T>` —
`Skip`/`Take` over a list are **deterministic by construction**. There is also no key to order by: a row is
a `Dictionary<string, object?>` whose columns each report picks for itself, and choosing one would
silently change every report's sort order, which is a product decision.

**So no key was chosen there.** What was wrong is upstream: several report handlers materialise an
unordered query and then sort it in memory by a non-unique key, and LINQ-to-Objects sorts *stably* — so the
tie order is whatever arbitrary order the database returned that time. Their sorts are over grouped
aggregates with no row identity, so they need judgement per report rather than a mechanical tiebreaker.
The contract is now written into `Paginate`'s own doc comment and **the callers are recorded as a
follow-up rather than changed**.

### What holds the line afterwards

`PagedListOrderingCoverageTests` scans every paged file and fails any whose ordering never names a unique
key, with a named allow-list carrying a reason per entry. It **matches an `Id` anywhere in the key list,
not last** — once a unique key appears the ordering is already total, and four handlers that lead with
`orderby r.Id descending` were flagged as offenders until it said so.

**`ApplyKeysetPaging` already exists on `BaseSpecification` and has zero callers.** It is the structurally
correct answer to this whole class of problem — offset paging re-reads the skipped rows and still drifts if
the set changes under it — but moving ninety endpoints onto it is a different task, and this one is the
tiebreaker.

### A regression the task Verify did not catch, and the run that did

The transformer walks an ordering chain term by term — and **stops at a comment line**. In
`NotificationCentre`'s inbox query the existing `.ThenByDescending(n => n.Id)` sits four comment lines
below its `OrderByDescending`, so the walker never saw it, concluded the chain had no tiebreaker, and
inserted an **ascending** one in front of it — silently flipping a defined order the codebase had
deliberately chosen, and which its own comment explains.

**The task's Verify filter passed with that in place.** The whole-project run is what failed, on a test
written for exactly this case: *`RowsSharingACreatedAt_StillComeBackInOneDefinedOrder`*. Reverted — the file
is byte-identical to before — and an audit across all 80 changed files found **no other** case where an
inserted tiebreaker stranded a later ordering term.

### Files

- **81 query handlers** across HR, EMR, Inventory, Pharmacy, Billing and Workflow
- `backend/src/Core/GreenLand.Application/Features/Hr/Reports/ReportRowBuilder.cs` (the contract)
- `backend/tests/GreenLand.Application.Tests/Common/Behaviors/PagedListOrderingCoverageTests.cs` (new)
- `backend/tests/GreenLand.Application.Tests/Features/Hr/StablePagingTests.cs` (new)

No primary sort key changed anywhere — every edit **appends**. No migration.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **245 passed, 0
failed, 0 skipped**. **Checked by mutation**: removing one tiebreaker fails the guard naming the exact file;
restored and re-run green.

## HIS-207 · An Arabic workflow template can actually render · 2026-09-24

`WorkflowEngine.RenderFromTemplateAsync` filtered `t.Locale == "en"`, hard-coded. The authoring
surface takes a locale and stores it — so an administrator could author and publish an Arabic template
through the supported command surface and **nothing would ever render it**.

It failed **loudly**, naming the locale in the error, and that is worth saying plainly: an administrator
who read the message could diagnose the cause. This was a disagreement between two halves of the
platform, not a silent swallow.

### Which side moved, settled from the requirements rather than from taste

The renderer's doc comment cites "NTF-TPL rules", and that document is in the repository. It settles the
direction three times over:

> **NTF-TPL-001** Templates MUST have stable code, version, channel, **locale**, subject/title, body and
> allowed variable schema.

> **§32 Notification Platform Responsibilities** … **Localization and language selection.**

> *(the worked example)* Code: `HR_LEAVE_APPROVAL_REQUIRED` … **Arabic equivalent is maintained as a
> separate localized template version.**

**So (b) — refusing non-English at authoring time — would have contradicted the requirements directly.**
The renderer moved.

### Where the locale comes from, and why not from the user

The **instance context** — the same free-form bag `deepLink` is already read from a few lines above. The
requirements list *"Locale and preferred language"* among the facts a workflow instance carries, and
**there is no per-user preferred language anywhere in this system** to read instead: `AppUser` has none,
and `WorkflowNotificationPreference` carries channel toggles only. (`PreferredLanguage` exists on
`Patient` — a different subject entirely.)

Reading the context needs **no new column, no migration and no new authoring surface**. Inventing a user
preference would have been all three, and a different task.

### It falls back rather than failing

An instance naming a locale with no published template falls back to `en`, so **adding a locale to a
context can never silently stop notifications that worked before**. When neither exists the message names
both locales tried — one naming only the fallback would send a reader looking for the wrong template.

Lookup is trimmed and lower-cased to match how `WorkflowNotificationTemplate.Create` stores a locale, so a
context saying `"AR"` finds the template an administrator authored.

### The Email channel: a finding, not a fix

**The requirements say Email is meant to have its own text.** NTF-TPL-001 makes channel a template
dimension, and **NTF-TPL-003** says *"Rendering must safely escape content according to channel (HTML,
plain text, push, SMS)"*. Today `WorkflowNotifier` creates an Email delivery carrying the **already-rendered
in-app notification**, so there is no Email renderer at all.

**That was not built here.** An Email renderer has to write different text into the delivery, and the
delivery table is out of this task's scope. Recorded as a follow-up with the rule that governs it, rather
than half-built.

### Files

- `backend/src/Core/GreenLand.Application/Features/Workflow/Engine/WorkflowEngine.cs`
- `backend/tests/GreenLand.Application.Tests/Features/Workflow/WorkflowTemplateLocaleTests.cs` (new, 6 tests)

The authoring surface, `WorkflowNotifier`'s preference and exemption logic, the delivery table and the
in-app rendering itself are all **untouched**. No migration.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **6 passed, 0
failed, 0 skipped**, and the whole workflow suite (`~Workflow`) → **142 passed, 0 failed, 0 skipped**,
which is what shows the renderer change broke nothing that rendered before. **Checked by mutation**:
hard-coding the locale back to `en` fails **4 of the 6** new tests; restored and re-run green.

## HIS-206 · "System-dispatched" is now a property of integration-event handlers, not a fact about one of them · 2026-09-24

`InProcessIntegrationEventPublisher` re-raises inside the caller's transaction and request scope. So an
`INotificationHandler<IntegrationEventNotification>` that sends a permission-gated command has it checked
against **whoever happened to trigger the event** — a storekeeper posting stock being asked for a billing
permission.

HIS-182's worker found exactly one such handler, fixed it, and said why that was not enough: *"that is a
fact about today, not a property of the design … it needs a call-graph walk rather than a type scan, which
is a task, not a line."* This is that task.

### What the walk found

**Five handlers, not one** — the population grew after HIS-182 measured it:
`AlertEventToNotificationHandler`, `InventoryCostToJournalHandler`,
and the pharmacy acceptance, cold-chain and stock-worklist projectors.

**One of them dispatches a command**, and **one command**: `InventoryCostToJournalHandler` sends
`CreateSystemJournalEntryCommand`. **It was already marked** `ISystemDispatchedRequest` — HIS-182 did that.
So the allow-list ships **empty**, and this guard pins a property that holds rather than repairing one that
did not. **The value is the property, not the count.**

### And the designed replacement makes the rule stricter, not looser

The publisher's own summary says the in-process leg is temporary and that `OutboxDispatcher` becomes the
delivery path. Under an async dispatcher **there is no user scope at all**, so `ISystemDispatchedRequest` is
the correct requirement under both the current and the designed transport. There was no reason to wait for
the transport.

### What the guard actually walks — and what it misses

It is a **source-text walk**, not a call graph: find the handlers by reflection, locate each one's source
file, read the command types that file constructs, resolve them, and require the marker. Three blind spots,
named in the test file rather than left for somebody to discover:

1. **File-granular, not class-granular** — a command named anywhere in a handler's file is attributed to
   that handler. This **over-approximates**, which is the safe direction: it can demand that more commands
   be marked, never fewer.
2. **It does not follow calls.** A handler that calls a helper which sends a command is invisible to it.
   **So a fourth test turns that blind spot into a failure**: a handler that injects `ISender`/`IMediator`
   but whose file names no command must be dispatching indirectly, and is refused until somebody looks.
3. **A command chosen at run time** — from a variable or a factory — passes unseen. Nothing does that today.

Real IL analysis would close (2) and (3) and is a different kind of thing from a unit test; for a population
of five handlers and one command it was not worth it. **A narrower guard that names its own blind spot is
worth more than one claiming coverage it does not have.**

### Files

- `backend/tests/GreenLand.Application.Tests/Common/Behaviors/IntegrationEventCommandDispatchCoverageTests.cs` (new, 4 tests)

**No production code changed** — nothing was found to fix. The allow-list follows
`ApproverIdentityCoverageTests`'s shape, including the test that fails when an entry stops being an
offender, so an exemption cannot outlive the problem it excuses. No migration.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **17 passed, 0
failed, 0 skipped** (13 before this task). **Checked by mutation**: removing `ISystemDispatchedRequest`
from `CreateSystemJournalEntryCommand` fails the guard naming *"CreateSystemJournalEntryCommand (sent
from InventoryCostToJournalHandler)"* — so the walk genuinely reaches the command rather than passing
because it found nothing; restored and re-run green.

## HIS-205 · A mis-recorded medication administration has a remedy · 2026-09-24

A recorded outcome is never rewritten — `EnsurePending()` refuses any second outcome, and that is right.
`CreateCorrection()` is the sanctioned alternative, producing a new row that points at the one it
supersedes and leaves it untouched.

**It had zero call sites — none in `backend/src`, none in `backend/tests`.** So a mis-recorded
administration had **no remedy of any kind**: rewriting correctly forbidden, correcting unreachable. A wrong
nurse, a wrong time, or a Given charted against a dose that was actually refused stayed in the clinical
record permanently.

Meanwhile `MedicationProfileCompletenessFeature` walks `CorrectsAdministrationId` to the root with a
`visited` set against cycles — **careful defensive code for a chain nothing could create.**

### Two steps, not one — the entity had already decided, with a reason

The correction starts `Scheduled` and carries no outcome; the corrector records it through the ordinary
given/not-given commands. That is not inherited by accident. The entity says so and says why — *"one way of
recording an outcome rather than a second, weaker one — and it is why this factory does not take an
outcome"* — and `CreateCorrection()` **takes no parameters**, so one-call would mean changing an entity
this task must not change.

The laboratory sibling corrects in one call because **a lab correction *is* the new value**. An
administration's outcome is a separate clinical act somebody has to perform, so it is recorded the way
every other one is.

### Who may correct: anyone holding `emr:mar:write`

Not the original nurse only. The error is usually found by somebody else — the next shift, or whoever
notices it was charted against the wrong patient — and requiring the originator would leave a wrong record
wrong whenever that person is off shift, **which is the harm this task exists to remove**.

Attribution is not weakened by that, and the tests say so: the new row is `Scheduled` with no
`AdministeredBy`, so **whoever records its outcome is recorded as having done so**. Nobody can put words
in another nurse's mouth, and the original row still says what it always said.

### A correction may itself be corrected

The entity documents the chain as transitive and the profile reader already resolves it to the root.
Forbidding chains would contradict both — and would mean a correction that was *itself* mis-recorded had no
remedy, **reintroducing this very defect one link along**.

The limit comes from the entity rather than the handler: a correction whose outcome has not been recorded
yet is `Scheduled`, and a `Scheduled` row has nothing to correct. Both the chain and its limit are tested.

### Files

- `backend/src/Core/GreenLand.Application/Features/Emr/MedicationAdministrations/Commands/` — command, validator, handler
- `backend/src/Presentation/GreenLand.API/Controllers/Emr/MedicationAdministrationsController.cs` — `POST {id}/corrections`
- `backend/tests/GreenLand.Application.Tests/Features/Emr/MedicationAdministrationCorrectionTests.cs` (new, 9 tests)

The entity, `EnsurePending`, `MedicationProfileCompletenessFeature` and the laboratory path are all
**untouched** — the first three are correct and the last is the model. No migration.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter over
`GreenLand.Application.Tests` → **25 passed, 0 failed, 0 skipped** (16 before this task), and over
`GreenLand.Domain.Tests` → **9 passed, 0 failed, 0 skipped**. **Checked by mutation**: making the handler
return the original instead of a correction fails **6 of the 9** new tests; restored and re-run green.

## HIS-204 · The production CORS policy is not a developer's laptop · 2026-09-24

```csharp
.WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:4200"])
```

**The key is defined nowhere** — not `appsettings.json`, not `appsettings.Development.json`, not
`docker-compose.yml`, not `ci.yml`/`deploy.yml`/`diagnose.yml`. So the fallback was not a development
convenience: **it was the production policy**, and the single origin production trusted was a developer's
Angular dev server — with `AllowCredentials()` behind it.

### Sized as a tidy-up, because that is what the evidence supports

Production serves the app and the API from **one origin**, which is what the cookie- and
BroadcastChannel-based SSO needs, so the default policy never engages today. **This is a guard against a
future topology change, not a breach that was open.** Nothing here claims otherwise.

### What Production does with no key: an empty list, not a startup failure

The estate has a model for refusing to start — HIS-195's own dev-secret branch, landed earlier today. **I
did not use it here**, and the reason is the sizing above: the key is absent from *every* deployment path,
so a startup guard would turn a policy that never engages into **an outage on the next boot of every
existing host**. That is building far more than a tidy-up.

An empty origin list is **fail-closed** instead: an unconfigured production host permits **no** cross-origin
request, which is both the safe answer and the true one. The default policy is still registered — `UseCors()`
throws without one — it simply trusts nobody.

### And the key is now discoverable

`appsettings.json` ships `"Cors": { "AllowedOrigins": [] }`. That is the sibling project's answer to the same
line — My_Villa has the identical `??` fallback and *defines* the key, which is the evidence that HIS's
missing entry was an omission rather than a decision. Somebody looking for the setting now finds it where
settings live, rather than only by reading `Program.cs`.

### Where the decision lives

`CorsOrigins.Resolve(configured, isDevelopment)` in the Application layer — a configured list always wins,
Development falls back to the dev server, Production falls back to nothing. It takes no ASP.NET types, so it
costs that layer nothing, and it puts the decision somewhere it can be **tested**: three lines inside
`Program.cs` could not be, and the task's own Verify runs `GreenLand.Application.Tests`.

Blank and whitespace-padded entries are dropped on the way through — a blank left by an
environment-variable override is the realistic way one appears, and a trailing space is a mismatch the
browser reports as a CORS failure with no explanation.

### Files

- `backend/src/Core/GreenLand.Application/Common/Configuration/CorsOrigins.cs` (new)
- `backend/src/Presentation/GreenLand.API/Program.cs`
- `backend/src/Presentation/GreenLand.API/appsettings.json`
- `backend/tests/GreenLand.Application.Tests/Common/Configuration/CorsOriginsTests.cs` (new, 8 tests)

`Cookies:Domain` is **untouched** — absent is correct there, cookies are host-only and its two reads agree.
No change to the SSO or cookie scheme, and none to the nginx topology question. No migration.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **23 passed, 0 failed,
0 skipped** (15 before this task). **Checked by mutation**: restoring the unconditional localhost fallback
fails **3 of the 8** new tests, including the Production one; restored and re-run green.

## HIS-203 · The Hangfire dashboard is behind an authorization filter · 2026-09-24

`app.UseHangfireDashboard("/hangfire")` was mounted with **no `DashboardOptions` and no filter**, and no
`IDashboardAuthorizationFilter` existed anywhere in the backend. **The application's own
`FallbackPolicy = RequireAuthenticatedUser()` does not reach it** — that governs endpoints routed through
ASP.NET authorization, while `UseHangfireDashboard` is middleware with its own mechanism
(`DashboardOptions.Authorization`).

The dashboard is not empty: **eleven recurring jobs**, whose arguments, history and
**trigger/requeue/delete controls** it exposes.

### The contrast is the point

This module's endpoint surface is exemplary — **312 controllers all `[Authorize]`**, every
`[AllowAnonymous]` in `AuthController` with an inline justification, and a closed-by-default fallback.
One middleware mount was outside all of it.

### The sibling's shape does not transfer, and that had to be measured

The model named for this task gates on `user.IsInRole(...)`. **HIS's `JwtTokenService` puts permission
claims in the token and no role claims at all**, so `IsInRole` would be false for everybody — a filter that
looked like a policy and was a locked door. The filter gates on a **permission claim** instead.

### Which permission, and the gap that is reported rather than filled

`admin:audit:read`. It is held by exactly **Technical Administrator** — whose own description is *"service/
infrastructure configuration as assigned"* — plus **Administrator**, which receives every seeded permission.
That is precisely the intended audience and nobody else.

**It is not a clean fit and that is not glossed.** The catalogue's nine `admin:*` codes are about users,
roles and the audit trail; **there is no code for background jobs or system operations**. A surface that can
trigger, requeue and delete jobs is write-grade, gated here on a read-grade grant. A dedicated
`admin:jobs:manage` would say what it means — **recommended, not invented**, since inventing one was
outside this task.

### It fails closed, and the consequence is stated

The access token is a **bearer token** — only the refresh token is a cookie, and the JWT handler has no
`OnMessageReceived` reading one — so **a browser navigating to `/hangfire` presents no credentials and is
refused.** The dashboard is therefore unreachable from a browser until somebody adds a token-bearing path.

That is the right default rather than an oversight: refusing everyone is strictly safer than today's
"whoever reaches the port", and the alternative is inventing an authentication route nobody asked for.

### Files

- `backend/src/Presentation/GreenLand.API/Middleware/HangfireDashboardAuthorizationFilter.cs` (new)
- `backend/src/Presentation/GreenLand.API/Program.cs` (the mount)
- `backend/tests/GreenLand.API.Tests/Middleware/HangfireDashboardAuthorizationTests.cs` (new, 6 tests)

The policy is a `static bool IsAuthorized(ClaimsPrincipal?)` that `Authorize` delegates to:
`DashboardContext` is abstract and the concrete one wants running job storage, so a test going through
`Authorize` would be testing Hangfire's wiring rather than this rule. Nothing else changed — the fallback
policy, the eight `AuthController` exemptions, the two health probes and the deployment edge are all
untouched.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**. **The task's Verify filter cannot reach
these tests** — it runs `GreenLand.Application.Tests`, and only `GreenLand.API` references Hangfire, so the
filter and its tests can only live in `GreenLand.API.Tests`. Both were run: the task's filter → **26 passed,
0 failed, 0 skipped** (pre-existing dashboard tests), and the same filter over `GreenLand.API.Tests` →
**6 passed**, with the whole project at **65 passed, 0 failed, 0 skipped** (59 before). **Checked by
mutation**: making the filter return `true` fails **4 of the 6** — every refusal case; restored and re-run
green.

## HIS-199 · A product can be declared non-returnable, and a narrow-index one un-substitutable · 2026-09-24

`MedicationProduct.SetReturnable` had **zero callers anywhere** — not production, not tests — and
`SetSupplyConstraints` had one, in `tests/`. Neither `Create` nor `Update` carried any of the three
fields, so every product that has ever existed answered with the default.

### What each default cost

- **`IsReturnable` defaults `true`** and gates HIS-093's per-product return rule
  (`ReturnIneligibilityReason.ProductNotReturnable`). **That gate was permanently open**: no product could
  be declared one the hospital will not restock, whatever it looks like coming back.
- **`SubstitutionAcceptability` defaults `AnyEquivalent`** and is written straight onto **every**
  replenishment requisition line. For a narrow-therapeutic-index product that is the wrong answer, and it is
  exactly what the field exists to say.
- **`SupplyPriority` defaults `Routine`.**

### The third one is bounded, and the bound is not glossed

`PriorityFor` raises the product's priority by shortage severity and by controlled/high-alert status with
`Math.Max`:

```csharp
priority = (SupplyPriority)Math.Max((int)priority, (int)fromShortage);
```

**So escalation always worked and still does** — a critical shortage raised a Routine product then, and
raises a saved Elevated one now. Only the **baseline** was unsettable. A test asserts a saved baseline is
raised rather than replaced, so nobody reads more into this change than is there.

### The wiring

The three fields are carried on `SaveMedicationProductCommand`, validated as enum members, returned by the
product DTO, and written by calling the two existing setters next to where `SetPreferred` is already
called.

**Null means leave as is**, as in HIS-198 and HIS-201: this is a full-save command a form posts in its
entirety, so a caller that does not yet send these must not quietly make a non-returnable product
returnable again. `SetSupplyConstraints` takes both of its fields together, so the one the caller did not
supply is carried through from the product rather than defaulted — otherwise renaming a product would reset
its substitution rule.

### Files

- `backend/src/Core/GreenLand.Application/Features/Pharmacy/MedicationCatalog/MedicationProductFeature.cs`
- `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/MedicationProductSafetyFieldWiringTests.cs` (new, 10 tests)

`ReturnEligibilityFeature` and `PharmacyReplenishmentFeature` are **untouched** — both were correct and
become effective now that the fields can be set. **No default policy is shipped** about which products are
non-returnable or substitution-restricted: that is a clinical decision. No migration — all three columns
already existed.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **65 passed, 0
failed, 0 skipped** (55 before this task). **Checked by mutation**: removing the setter call fails **7 of
the 10** new tests, including the end-to-end one where the return rules refuse a saved non-returnable
product; restored and re-run green.

## HIS-198 · After-hours routing can be switched on · 2026-09-24

Four setters on `PharmacyLocation` — the after-hours fallback, the override-reason flag, the weekly hours
and the supplying store — were called **only from `tests/`**, and every property behind them is
private-set. Meanwhile `PharmacyRoutingService` reads all four **in production**:

- `Where(l => l.AfterHoursFallbackLocationId is not null)` — a query whose result was always empty,
- four `Include(l => l.Hours)` over an always-empty collection,
- a fallback branch that could never be taken,
- `RequiresAfterHoursOverrideReason`, always false.

The entity's own comment is the indictment: *"Null means there is nowhere to fall back to … an order
queued at a locked door at 3 a.m. is worse than one nobody routed."* **Every order was queued at the
locked door**, because the fallback could not be configured.

### The wiring

The four fields are carried on `SavePharmacyLocationCommand` and applied beside the
`SetReservesAllVerifiedOrders` call that was already there — one of five was wired, now five of five.

**Null means leave as is**, as in HIS-201, so a caller that does not yet send them cannot silently clear a
configured fallback. **Clearing stays expressible by the domain's own convention**: `SetAfterHoursFallback`
and `SetSupplyingWarehouse` both already read `Guid.Empty` as *no value*, so passing `Guid.Empty` clears;
an empty weekly-hours list clears the week and returns the location to `OpensAt`/`ClosesAt`.

### The week needs a two-phase write, and that is not incidental

`PharmacyLocationHours` has a **filtered unique index on `(PharmacyLocationId, Day)`** and the entity
soft-deletes, so a removal is an update: replacing Monday 08:00–16:00 with Monday 10:00–18:00 collides
inside one batch. The handler deletes, saves, then inserts — the same shape and the same reason as
`MedicationConceptFeature.ReplaceChildrenAsync`. The new rows are also added to the set explicitly,
because a child whose id is assigned in the domain and handed to a tracked parent is inferred `Modified`
and its insert becomes an UPDATE against a row that is not there.

### A pre-existing defect this uncovered and did NOT fix

**`ListPharmacyLocationsQuery` does not translate at all.** Its warehouse join boxes both keys to
`object` (`outerKeySelector: p => (object)p.WarehouseId`), and EF refuses the expression. **No test has
ever executed this query** — the only reference to it in `backend/tests` is the file added here, which is
how it surfaced. It is outside this task's scope (the command, its validator and its handler), so it is
recorded rather than repaired, and the new tests read back off the entity instead.

The three scalar fields were still added to `PharmacyLocationDto` so the query reports them once it runs.
The week is deliberately **not** on that DTO: it backs a list screen, and loading each location's week
there is the per-row fan-out the warehouse labels are joined to avoid.

### Files

- `backend/src/Core/GreenLand.Application/Features/Pharmacy/Locations/PharmacyLocationFeature.cs`
- `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/PharmacyLocationRoutingConfigurationTests.cs` (new, 12 tests)

`PharmacyRoutingService` is **untouched** — it was correct, and was reading configuration that could not
exist. Which location should be whose fallback is an operational decision and **no default map is**
**shipped**. No migration: all four columns and the hours table already existed.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **27 passed, 0
failed, 0 skipped** (15 before this task). **Checked by mutation**: disabling the fallback wiring fails **4
of the 12** new tests, including the end-to-end one where routing sends a closed location's order to its
fallback; restored and re-run green.

## HIS-202 · The chart's pharmacy-status read is reachable, and a guard makes the next one impossible · 2026-09-24

`GetPharmacyStatusForPatientQuery` demanded `emr:medication-orders:read`. **No seed row has ever
created that code.** `AuthorizationBehavior` has no bypass and no administrator exception, so the
permission could be granted to nobody and **every call was refused for every user** — including
Administrator, which receives every permission the catalogue creates and could not receive one that was
never in it.

What that cost: the feature is the *return leg* of prescribing. Its own comment says a prescriber *"had no
way to see whether their order had been verified, queried or dispensed without phoning."* The return leg
was built and then 403 for everybody.

### Which side was wrong, settled from the spec and from the code beside it

**The spec does not create a distinct permission for this read, and the block's suggested alternative code
was the wrong one.** §41 of the pharmacy requirements is *Billing, Insurance and Revenue Integration* —
the citation in the query's own comment does not point at a permissions rule. The governing sentences are
in §2 and §47:

> **EMR ownership:** EMR owns patient clinical record, medication orders as clinical intent where
> configured, allergies/problems/diagnoses and administration record context. *(§2)*

> Permission-based access by **pharmacy function**, facility/location and medication/control class. …
> Patient medication data visible only when clinical/business relationship and role permit it. *(§47)*

This is not a pharmacy function; it is an EMR chart read of **patient medication data**. And the decisive
precedent is one folder away: `ListMedicationOrdersForPatient` — the same patient, the same medication
orders, the same chart — demands `emr:medications:read`, *"View patient medication history."*

So the query now demands that. **Not the `emr:orders:read` the task proposed**: that guards
`ListClinicalOrdersForPatient` and the order sets, and a medication order is a separate entity from a
clinical order here.

**A new code was rejected on purpose.** A caller who cannot list the orders has nothing to line these
statuses up against, so a separate grant would gate nothing while creating a second permission covering
one read.

### The guard that makes it the last one

`DemandedPermissionCodeSeedingTests` reflects over every `IRequirePermission` request in the Application
assembly and asserts its code exists in the seeder's catalogue. It is `PermissionCoverageTests` next door
turned the other way round: that one asserts every request declares **how** it is authorized, this one that
the code it names **can exist**. Both derive their subject by reflection rather than from a hand-kept list.

To let it read the catalogue without writing the eight-way `Concat` out a second time — a second copy of a
list being a list that can disagree — the seeder now exposes `PermissionCatalog` and seeds from it.

### Files

- `backend/src/Core/GreenLand.Application/Features/Emr/MedicationOrders/Queries/GetPharmacyStatusForPatient/GetPharmacyStatusForPatientQuery.cs`
- `backend/src/Infrastructure/GreenLand.Persistence/Seed/IdentitySeeder.cs` (the catalogue, nameable)
- `backend/tests/GreenLand.Application.Tests/Common/Behaviors/DemandedPermissionCodeSeedingTests.cs` (new)

No migration, no role-assignment change, and `AuthorizationBehavior` is untouched.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **5 passed, 0
failed, 0 skipped**; the seeder and role guards → **28 passed, 0 skipped**. **Checked by mutation**:
putting the old code back fails the new guard with the exact message *"emr:medication-orders:read
(demanded by …GetPharmacyStatusForPatientQuery)"*; restored and re-run green.

## HIS-201 · A cold-chain transit breach can be flagged, because the allowance can now be set · 2026-09-24

`MedicationConcept.SetStorageRules` had exactly one caller and it was in `tests/`. So
`RequiresLightProtection`, `RequiresControlledAmbient` and `MaxTransitMinutes` were false, false and
null on **every concept that has ever existed**.

### What that cost

```csharp
ExceedsTransitAllowance => MaxTransitMinutes is { } max && MinutesOutOfStorage > max
```

With the allowance always null, this was **false for every hand-off ever recorded** — and the flag is on
the DTO and on a screen. **A screen reported "within allowance" for a vaccine that had sat out for six
hours.** The bridge, `ColdChainRules.MaxTransitMinutesAsync`, filters on
`concept.MaxTransitMinutes != null`, so it matched nothing and returned null on every call.

Separately, `RequiresLightProtection` feeds the patient pickup instruction, so **no instruction has ever
mentioned protecting a medicine from light.**

The existing `ColdChainTests` asserted both outcomes — by calling the setter directly, i.e. proving the
logic with an allowance the application itself could not set.

### The wiring, and one decision inside it

The three fields are carried on `SaveMedicationConceptCommand`, validated (1–1440, the bound the domain
setter already enforces), returned by the detail query, and written by calling the existing setter next to
where `SetLotSelectionRule` is already called.

**They are nullable, and null means *leave as is*** — the same contract the line above them uses. A plain
`bool` defaulting to `false` would have been simpler and wrong: this is a **full-save command that a form
posts in its entirety**, so any caller that does not yet know about these fields would silently clear a
rule somebody had deliberately set. Two tests pin that.

### `RequiresControlledAmbient` has no reader, and did not get one

Nothing in `src` or `tests` reads it. It is carried because the setter takes all three in one call.
**No consumer was invented for it** — that would be building a feature nobody asked for and calling it
wiring.

### Files

- `backend/src/Core/GreenLand.Application/Features/Pharmacy/MedicationCatalog/MedicationConceptFeature.cs`
- `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/MedicationConceptStorageRuleWiringTests.cs` (new, 13 tests)

`ColdChainRules`, `ColdChainHandoff` and `MedicationInstructionsFeature` are **untouched** — they were
already correct and become effective now that the rules can exist. No clinical values are shipped: what a
medicine's transit allowance should be is a pharmacy decision. No migration — the three columns already
existed.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **64 passed, 0
failed, 0 skipped** (51 before this task). **Checked by mutation**: disabling the setter call fails **5 of
the 13** new tests — both read-back paths, the allowance query, the pickup instruction and both
preserve-on-partial-save cases; restored and re-run green.

## HIS-200 · The two paediatric dose ceilings can be set, so the calculator can apply them · 2026-09-24

The dose calculator takes the strictest of **four** ceilings. Two of them —
`MaxDosePerKgPerDay` and `MaxSingleDosePerBsa` — could only be set by calling
`MedicationDoseRule.SetPaediatricLimits`, **whose only caller was a test**. So they were null on every
rule that has ever existed, `Strictest(...)` returned null for both, and two of the four clauses in
`PaediatricCheck`'s exceedance test were dead code.

**The bound, not overstated:** single-dose and per-kilogram-single-dose checking always worked. Only the
cumulative-daily and body-surface-area ceilings were inert.

### The wiring, and nothing else

`CreateMedicationDoseRuleCommand` carries the two limits, the validator requires each to be positive
when given, and the handler calls the existing setter after `Create`. The entity is unchanged, and its
own reason for keeping these out of `Create` is preserved: *"these narrow a rule that already exists,
they do not make one out of nothing."* A rule still has to set one of the single-dose limits to exist.

Both are also returned by the rules query — **a limit that cannot be read back is a limit nobody can check.**

### No clinical values are shipped

Neither limit gets a default. What counts as a safe daily or BSA ceiling is a pharmacy decision per
medicine, and **an invented number that fires looks exactly like a checked one**.

### The second guard is now reachable, which was the question to answer

`PaediatricCheck` refuses to evaluate when a limit exists without the input to test it — *"the case
worth being loud about: it is the one that looks evaluated and is not."* It keys on the limit being
**non-null**, so while the limit could never be non-null the clause was unreachable. **It is reachable
now**: a daily ceiling with no frequency, and a BSA ceiling with no body-surface-area, each return
`CannotEvaluate`. Both are tested.

### A correction to the brief

The task said the all-null `NotApplicable` branch *"can never be reached"* because `Create` enforces at
least one limit. **It was already reachable.** `Create` requires one of `minSingleDose`,
`maxSingleDose`, `maxSingleDosePerKg` — and `minSingleDose` is **not** one of the four the check
looks at, so a rule carrying only a *minimum* dose passes `Create` and presents four nulls. Pinned by a
test rather than left as a note.

### Files

- `backend/src/Core/GreenLand.Application/Features/Emr/DecisionSupport/DecisionSupportFeature.cs`
- `backend/tests/GreenLand.Application.Tests/Features/Emr/DecisionSupport/PaediatricDoseLimitWiringTests.cs` (new, 11 tests)

The consumer, `backend/src/Core/GreenLand.Application/Features/Pharmacy/DoseSafety/DoseCalculationFeature.cs`,
is **untouched** — it was already correct and becomes effective now that the limits can exist. No migration:
the two columns already existed on the entity and in the schema.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **38 passed, 0
failed, 0 skipped** (27 before this task), `PharmacyPlanCoverageTests` included. **Checked by mutation**:
disabling the setter call fails both read-back tests and leaves the nine others green — the honest result,
since the check-behaviour tests exercise the domain method directly; restored and re-run green.

## HIS-196 · A reviewer can send an authorization request back for more information · 2026-09-24

A pharmacy authorization request could be approved, rejected or cancelled. There was no *"send back for
more information"*, so **the only way to ask a prescriber a question was to reject them** — a different
clinical meaning, and one that does not take the versioned resubmission path the entity was designed
around.

### Everything except the command already existed

- `PharmacyAuthorizationRequest.Return` was written, with a doc comment describing exactly this.
- `Submit` already accepts a `Returned` request, increments `RequestVersion` and clears the workflow
  linkage, under the comment *"A resubmission after a return answers a different question from the one that
  was returned."*
- The open-requests query already lists `Returned` beside `Draft` and `Submitted`.

**Nothing could produce the status.** The only assignment of `PharmacyAuthorizationStatus.Returned` in
`backend/src` was inside `Return()` itself, and `Return()` had no callers.

### The permission: its own, and narrow

A new `pharmacy:authorizations:return`, granted to **Pharmacist** and **Pharmacy Manager**.

It cannot ride on `pharmacy:authorizations:request`: that grant belongs to whoever *raised* the request,
and sharing it would let any requester return anybody else's. It is not a denial either, so it does not
belong with a future approve/reject grant. This estate names a distinct code per high-trust act —
`pharmacy:cold-chain:decide`, `pharmacy:environment:decide`, `billing:journal-entries:approve` beside
`:write` — and **a code that says exactly what it permits cannot overstate later**.

### The workflow seam is the linkage the entity already clears

`Return()` nulls `WorkflowInstanceId`, `WorkflowTaskId` and `WorkflowRequestVersion`, and those are exactly
what `AcceptsOutcomeFor` checks. So a decision arriving from the detached instance afterwards is logged
as stale and ignored, rather than landing on a question that has since been rewritten. **The handler does
not reach into the workflow to cancel anything** — that is tested, not assumed.

### One guard the entity does not have

`Decide` only refuses a request that is already *decided*, and a **draft** is not decided — so without a
check, "send back for more information" would apply to something nobody has ever seen. The handler
requires `Submitted` or `PendingExternalApproval`.

### Files

- `backend/src/Core/GreenLand.Application/Features/Pharmacy/Authorization/PharmacyAuthorizationFeature.cs`
- `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/PharmacyAuthorizationsController.cs`
- `backend/src/Infrastructure/GreenLand.Persistence/Seed/IdentitySeeder.cs` (permission + two role grants)
- `backend/tests/GreenLand.Application.Tests/Features/Workflow/PharmacyAuthorizationWorkflowIntegrationTests.cs` (8 added)

No migration — the permission is seeded data, not a model change.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter over
`GreenLand.Application.Tests` → **16 passed, 0 failed, 0 skipped** (8 before this task). The role and
permission guards → **89 passed, 0 skipped**. **Checked by mutation**: disabling the returnable-status
guard fails the draft case only — the already-decided case stays green because the entity defends it too,
which is the honest reading; restored and re-run green.

## HIS-195 · Production will not start on the signing secret this repository ships · 2026-09-24

`appsettings.Development.json:7` has carried
`"dev-only-local-secret-key-do-not-use-in-production-32chars-min"` since `191e476c` (2026-08-23).
It is 62 characters, so **HIS-185's length rule is perfectly happy with it**. Anybody who can read this
repository can mint a token a deployment running on it would accept.

What stood between that and production was only that the file loads under
`ASPNETCORE_ENVIRONMENT=Development` — which holds exactly as long as nobody deploys with that variable
set, **the case a default-key guard exists to catch**. Both sibling products guard the key itself rather
than the file it lives in.

### One more branch in the guard that was already there

```csharp
if (string.Equals(environmentName, "Production", StringComparison.OrdinalIgnoreCase)
    && string.Equals(jwtSettings.Secret.Trim(), KnownDevelopmentSecret, StringComparison.OrdinalIgnoreCase))
```

**Ordering is preserved in both directions, and both are tested.** A missing `Jwt` section still fails
first, on the section. A short secret in Production still fails on its length, because a six-character
secret is wrong in every environment and HIS-185's message is the more useful one when both rules could
fire.

### How the guard knows it is in Production

`AddIdentity` takes the environment name as a **required parameter**, and `Program.cs` passes
`builder.Environment.EnvironmentName`. It is not read out of `IConfiguration`: the host keeps the
environment under more than one key depending on how it was launched, and **a guard that silently resolves
nothing is a guard that silently does not run**. A required parameter cannot be forgotten at a call site.

### The duplicated constant, enforced rather than trusted

The known value lives beside the guard — `GreenLand.Identity` has no business reading the API project's
configuration at startup — which leaves a constant and a JSON file that must stay equal with nothing in the
application keeping them so. **A test reads `appsettings.Development.json` from disk and asserts the two
are the same string**, so changing one without the other turns the build red naming both. That is the part
the sibling implementation leaves to discipline.

### Exact or normalised: normalised, and it is stated

Trimmed and case-insensitive. A trailing newline picked up from a shell here-doc, or a value that went
through something which upper-cased it, is the realistic way this string gets moved between deployments,
and exact equality waves all of those through. Three such near-misses are tested.

**It does not catch a secret derived from this one by changing a character.** Nothing short of entropy
analysis would, and a guard claiming to would be worse than one that says what it checks.

### Files

- `backend/src/Infrastructure/GreenLand.Identity/DependencyInjection.cs`
- `backend/src/Presentation/GreenLand.API/Program.cs` (passes the environment)
- `backend/tests/GreenLand.API.Tests/Configuration/JwtSecretStrengthTests.cs` (8 added)
- `backend/tests/GreenLand.API.Tests/Middleware/AuthorizationFallbackTests.cs` (call site)

The dev secret **stays in** `appsettings.Development.json`: it is what makes a local run work with no setup,
and a test pins that development on that exact value is undisturbed.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter → **16 passed, 0
failed, 0 skipped** (8 before this task), and the whole `GreenLand.API.Tests` project → **59 passed, 0
failed, 0 skipped**. **Checked by mutation**: disabling the new branch fails **exactly the four new
Production cases** and leaves the other twelve green; restored and re-run green.

## HIS-194 · A dashboard caption states the window the server actually used · 2026-09-24

Three inventory dashboard charts captioned themselves with numbers typed into the locale files:
*"Top 10 items by quantity issued, last 3 months."*, *"…last 12 months."*, *"…per warehouse, last 3
months."* All three numbers are **request parameters**, so a caller asking for six months read a caption
that said three.

### The clamp is what made it survive

```csharp
var top = request.Top is < 1 or > 100 ? 10 : request.Top;
var monthsBack = request.MonthsBack is < 1 or > 36 ? 3 : request.MonthsBack;
```

A request for 48 months is silently reduced to 3 — **and the caption is then accidentally right**. A
caption wrong for some inputs and right for others is much harder to notice than one that is always
wrong.

### Measured before building: ten literals, not six

The block named two captions. There are **eight keys in each of the two catalogues** — three captions,
two aria labels for screen-reader users, and three empty-state sentences, all naming a window. Two of
the keys **named the number in the key itself** (`noConsumption3Months`, `noConsumption12Months`), which is
the same defect one layer up; they are now `noConsumptionInWindow` and `noTrendInWindow`.

### Where the numbers come from now

All three DTOs already reported the window they used — `monthsBack`, **after** the clamp — so the caption
reads the response. The page follows the precedent already in the same file, where the expiry tile and the
cover heatmap take `{{days}}` from their own responses.

The **row count** is the bars on screen rather than the requested limit: the server reports the window but
not the `top` it applied, and *"Top 7 items"* is true of a chart with seven bars whatever was asked for.
Adding a field to the DTO would have been a second source for a number the rendered chart already knows.

### The client defaults are gone rather than kept in step

`dashboard.service.ts` declared `top = 10, monthsBack = 3` and `monthsBack = 12` — a second set of
defaults that agreed with the handler by coincidence. They are now optional parameters: omitting one sends
nothing (`toHttpParams` drops `undefined`), the handler applies its own default, and the response says
which window it used. **There is one default and it belongs to the server**, which is stronger than two
kept equal.

### A caption with nothing to say says nothing

Before its report arrives — or if the request fails — the window is unknown, and the caption is hidden
rather than rendered with a blank or a guessed number. A fallback constant would have been the third copy
this task removed.

### Arabic

A placeholder cannot carry Arabic's plural agreement (3–10 takes أشهر, 11+ takes شهراً) in one string.
`ar.json` already settled the same question for days — `{{days}} يوماً` in five existing keys — so the
months follow that house form. A per-number plural needs real plural support, which is not configured here.

### Files

- `frontend/his-inventory/public/i18n/en.json`, `ar.json`
- `frontend/his-inventory/src/app/dashboard/dashboard.page.ts`
- `frontend/his-inventory/src/app/dashboard/dashboard.service.ts`
- `frontend/his-inventory/src/app/dashboard/dashboard.page.spec.ts` (3 added)
- `frontend/his-inventory/src/app/dashboard/dashboard-caption-window.spec.ts` (new)

Verified: `npx nx run-many -t lint test --projects=his-inventory` → lint clean, **24 suites, 116 tests
passed**. **Checked by mutation**: putting the literal caption back fails **4 tests across 2 suites**;
restored and re-run green.

## HIS-193 · An exported cell cannot run as a formula when somebody opens the file · 2026-09-24

Every inventory and pharmacy list becomes a CSV on `?format=csv`, and the columns are **reflected from
whatever the DTO carries** — supplier names, item descriptions, notes. The quoting was RFC 4180 and nothing
else:

```csharp
if (value.IndexOfAny([',', '"', '\n', '\r']) < 0) return value;
```

A cell beginning `=`, `+`, `-` or `@` contains none of those four characters, so it went out unquoted and
unmodified — and Excel, LibreOffice and Sheets each evaluate it as a formula on open.

### There were two implementations, and both emit bytes a user downloads

The task required establishing which one is the emitter before fixing anything. **It is both**, through the
same filter. `CsvExportResultFilter` is registered globally at `Program.cs:81`, and its `Serialise` forks:

```csharp
if (maps.For(rowType) is { } map)
    return (name, CsvExportWriter.Write(rows, map, language));   // → CsvExportWriter.Quote
...
builder.AppendLine(string.Join(',', columns.Select(c => Quote(Humanise(c.Name)))));   // → its own Quote
```

A row type **with** a column map is written by `CsvExportWriter.Quote`; one **without** falls back to the
filter's own copy. Neither was dead, and neither called the other — two copies of a rule held together by
two doc comments that happened to match word for word. Fixing either alone would have left half the export
surface emitting formulas.

So the filter's copy is now `public static string Quote(string value) => CsvExportWriter.Quote(value);` —
one implementation, and they cannot drift again.

### The neutralisation, and why not the other one

A **leading apostrophe**, which every spreadsheet reads as *"the rest of this is text"* and does not display.

**Forcing the quoted form does not work**, and that is worth recording because it is the intuitive fix:
quoting is a CSV-level construct, so the reader strips the quotes and evaluates what is inside. `"=1+1"`
is still a formula. Quoting makes a value *parse* correctly; it says nothing about what the spreadsheet then
does with it.

### The carve-out that keeps financial exports usable

A blanket rule on those four characters turns **every negative number** in every financial export —
`-1234.56`, a variance, a credit, an adjustment — into a text cell that will not sum. By the time a value
reaches `Quote` it is already a string, so the guard cannot ask what it meant. It asks instead whether the
text parses as an invariant number, and leaves it alone if it does. Nothing is traded away: a formula
payload carries an operator, a function name or a reference, none of which parse as a number.

### Preconditions, stated rather than overclaimed

This needs outsider-influenced text in an exported field **and** a recipient opening the file with formula
evaluation on. Supplier names and free-text notes are the realistic candidates. The guard ships regardless
of how narrow that looks today, because the choke point is one function and **the next DTO added to an
export is audited by nobody**.

### Files

- `backend/src/Core/GreenLand.Application/Common/Export/ExportColumnMap.cs` (the one implementation)
- `backend/src/Presentation/GreenLand.API/Middleware/CsvExportResultFilter.cs` (now delegates)
- `backend/tests/GreenLand.Application.Tests/Features/Shared/CsvExportFormulaNeutralisationTests.cs` (new, 8 tests)
- `backend/tests/GreenLand.API.Tests/Middleware/CsvExportResultFilterTests.cs` (6 added, both paths end to end)

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter over
`GreenLand.Application.Tests` → **9 passed, 0 failed, 0 skipped**, over `GreenLand.API.Tests` → **13 passed,
0 failed, 0 skipped**; widened to every export test, **36** and **13** passed, so the RFC 4180 output the
existing suite pins is byte-identical. **Checked by mutation**: disarming the guard fails **5 tests in each
project**; restored, rebuilt, re-run green.

## HIS-192 · A replayed punch batch is refused, instead of being recorded twice in silence · 2026-09-24

Device punch ingest accepted an `ImportBatchId`, stored it on every row and indexed it — and **read it
back nowhere**. An idempotency key nothing reads is a promise the system does not keep: a vendor adapter
that re-POSTs a batch whose response it never saw got a second copy of every punch in it, silently.

### The question came first, because the answer decided which fix was right

Does a duplicated punch change a computed attendance record? **No** — and the reason is the pairing rule in
`AttendanceCalculator`, quoted rather than assumed:

```csharp
var rawCheckIn = punchesInWindow
    .Where(p => p.PunchType == PunchType.CheckIn)
    .OrderBy(p => p.PunchTimestamp)
    .FirstOrDefault();

var rawCheckOut = punchesInWindow
    .Where(p => p.PunchType == PunchType.CheckOut)
    .OrderByDescending(p => p.PunchTimestamp)
    .FirstOrDefault();
```

A day is the **earliest check-in and the latest check-out**, and worked time is the distance between those
two instants — not a sum of in/out intervals. A duplicate carries the same instant as the punch it copies,
so it collapses. `AttendanceRecalculationRunner` uses the punch count for one thing only
(`punches.Count == 0`), which a duplicate cannot change either.

**So the minutes were never wrong.** What was wrong is the raw ledger — the audit trail whose own entity
doc comment calls it *immutable historical facts* — quietly growing a second copy of a day.

### The fix

The handler now reads the key it was already storing, and refuses a batch id that has been ingested before
with `RawAttendanceTransaction.DuplicateImportBatch`. A **null** batch id claims no idempotency and is left
alone — refusing it would be refusing a claim nobody made, and that is the branch the manual and
single-punch paths take. The check spans devices rather than being per device: a Guid is globally unique
by construction, so the same id from a second device is the same retry routed differently.

### The race, left open on purpose and said out loud

This is a read-then-write in the handler, so two genuinely simultaneous replays of one batch could both
pass. **That is acceptable here and only here**: what gets through is duplicate raw rows, which the pairing
rule above collapses. Closing it properly means a unique index, and a unique index cannot be added blind —
it would fail to apply against any existing duplicate rows, which cannot be checked without running the
database. Banked as a follow-up rather than guessed at.

The first test is what keeps that reasoning honest rather than merely stated: it ingests the same day
twice under *different* batch ids, asserts all four raw rows are on the ledger, and asserts the computed
record did not move. If the calculator ever starts summing intervals, it goes red and the handler check
stops being good enough.

### Files

- `backend/src/Core/GreenLand.Application/Features/Hr/RawAttendance/Commands/IngestDevicePunches/IngestDevicePunchesCommandHandler.cs`
- `backend/src/Core/GreenLand.Application/Features/Hr/RawAttendance/Commands/IngestDevicePunches/IngestDevicePunchesCommand.cs`
- `backend/src/Core/GreenLand.Domain/Entities/Hr/RawAttendanceTransaction.cs`
- `backend/src/Core/GreenLand.Domain/Entities/Hr/AttendanceCalculator.cs` (the pairing rule, written down where it lives)
- `backend/tests/GreenLand.Application.Tests/Features/Hr/RawAttendance/DevicePunchReplayTests.cs` (new, five tests)

No migration — the column and its index already existed; only the reading of them is new.

Verified: `dotnet build GreenLand.slnx -c Release` → **0 errors**; the task's filter over
`GreenLand.Application.Tests` → **28 passed, 0 failed, 0 skipped**, and over `GreenLand.Domain.Tests`
→ **13 passed, 0 failed, 0 skipped**. **Checked by mutation**: disarming the refusal fails **2** of the five
new tests (the refusal itself and the "records nothing" count); restored and re-run green.

## HIS-191 · A pharmacist is told to reload only when reloading would help · 2026-09-24

`isWriteConflict` was `error.status === 409`, and `writeErrorMessage` short-circuits on it with a
translated *"this was changed by someone else — reload"*. Everything about that is right for a
concurrency conflict. **But `ApiControllerBase` maps every `ErrorType.Conflict` to 409 as well, and
pharmacy raises 172 of them** — `CaseSupply.Unreconciled`, `Clarification.NotOpen`,
`CleanRoomWorkArea.Inactive` and the rest.

A pharmacist who hit `CaseSupply.Unreconciled` was told the record had been changed by somebody else and
to reload. **Nobody had changed anything, so reloading changed nothing** — and the server had written the
actual reason, which the short-circuit discarded before HIS-171's `message` field could carry it.

### The discriminator, quoted rather than assumed

The acceptance required confirming which field distinguishes the two before relying on it.
`GlobalExceptionHandler` builds a **separate** `ProblemDetails` for `DbUpdateConcurrencyException`,
and the distinguishing field is its **`Title`**:

```csharp
Status = StatusCodes.Status409Conflict,
Title = "Record.ConcurrencyConflict",
Detail = "This record was changed by someone else since you loaded it. Reload and try again.",
```

Every other 409 carries the business code in that same field, because `ResultExtensions.Problem` puts
`error.Code` there. And `AppError.title` **already carries it** — its own doc comment names
`"Record.ConcurrencyConflict"` as an example — so nothing had to be plumbed.

### The fix

```ts
isAppError(error) && error.status === 409 && error.title === CONCURRENCY_CONFLICT_TITLE
```

One file, one condition. The fourteen call sites are untouched, as the helper's own doc comment intends.
Every non-concurrency 409 now falls through to `error.message`, which already carries the server's
`detail`; the concurrency 409 keeps its locally translated sentence, because the server writes that one
in English only and this app runs in Arabic too.

### Why it survived this long

A subset of those 172 genuinely are already-moved states — `AlreadyStopped`, `AlreadyReviewed`,
`AlreadyDecided` — where "reload" is passable. **It was right often enough to look right.**

### A test that was asserting the defect

The existing spec had a page-level case passing a 409 titled `Destruction.WrongStatus` and asserting the
reload sentence — **it was pinning the bug**. It now carries the title the server actually writes for a
concurrency conflict, and a sibling asserts the business-conflict 409 shows the server's sentence instead.

### Files

- `frontend/his-pharmacy/src/app/shared/write-conflict.ts`
- `frontend/his-pharmacy/src/app/shared/write-conflict.spec.ts`

The helper exists in `his-pharmacy` only — checked, so no other app inherits the change.

Verified: `npx nx run-many -t lint test --projects=his-pharmacy` → lint clean, **198 tests passed across
37 suites**. **Checked by mutation**: reverting the condition to status-only fails **4** tests — the
business-conflict recognition, the business-conflict sentence, and both page-level cases.

## HIS-190 · The person who asks for stock to be destroyed can no longer approve its destruction · 2026-09-24

`ApproveDisposalRequestCommandHandler`'s doc comment says *"the person who wants stock gone should not
be the only person who agrees it should go"* — and that was carried entirely by **requiring a different
permission, which one person can hold both of**. Destruction is irreversible, so the comment was the
specification and nothing implemented it: the HIS-151 shape, on a path that ends in an incinerator.

### Where the rule lives, and why — the acceptance asked for the argument

**In the entity**, with the handler asking its predicate. The deciding measurement is that **three call
sites approve a disposal**, not one:

| caller | approver it passes | affected? |
|---|---|---|
| `ApproveDisposalRequestCommandHandler` | the authenticated caller | **yes — this is the human door** |
| `ApplyDisposalRequestOutcomeHandler` (workflow) | `null` | no: no human approver to compare |
| `InventoryStockGateway` (pharmacy) | `DisposedByUserId ?? WitnessedByUserId` | no: it creates the request **without a requester** |

A handler-only rule would have been a rule the other two doors did not have — HIS-177's meta-finding
exactly. And the entity owns both `RequestedByUserId` and `ApprovedByUserId`, so this is an invariant
over its own state that needs nothing injected to decide.

**The handler still asks first**, because the acceptance wants a named refusal
(`Disposal.CannotApproveOwnRequest`) rather than the generic `Disposal.CannotApprove` its catch
produces. But it asks `IsRequestedBy` rather than re-implementing the comparison, **so there is one
predicate with two uses** — the handler's for the message, the entity's for the guarantee — and they
cannot disagree about who the requester was.

### The "is not null" half is load-bearing

A request with no recorded requester must **not** be refused: rows raised before the field existed have
none, and neither does the pharmacy path. **A missing requester is not evidence that this approver was
the requester** — the same reasoning `JournalEntry`'s maker-checker needed for its historical rows.

### Files

- `backend/src/Core/GreenLand.Domain/Entities/Inventory/DisposalRequest.cs` — `IsRequestedBy` and the
  invariant in `Approve`.
- `.../Features/Inventory/Disposals/DisposalRequestFeature.cs` — the named refusal.
- `backend/tests/.../Features/Inventory/Disposals/DisposalRequestTests.cs` — three cases.
- `backend/tests/GreenLand.Domain.Tests/Entities/Inventory/DisposalRequestTests.cs` — **new, and the
  first domain-level coverage this entity has had**: it pins the invariant independently of the handler,
  which is what the placement argument rests on.

No migration — `RequestedByUserId` already existed, which is why this approval path was the one where the
rule was three lines away. Nothing left HIS-180's `KnownWithoutAnApprover` list, because disposals were
never on it.

Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; `dotnet test` filtered
`Disposal|ApproverIdentity` → **36 passed, 0 failed, 0 skipped** (Application) and **4 passed, 0 failed,
0 skipped** (Domain — the filter matched nothing there before this task). **Checked by mutation**:
disabling both branches fails **only** the new refusal test and leaves **28** passing, including the
different-approver and no-requester cases and every pre-existing disposal test.

## HIS-189 · An acknowledgement now records who signed and who wrote it down, which are not the same person · 2026-09-24

`DisciplinaryAction.AcknowledgeByEmployee(string acknowledgedBy, …)` stored the employee's signature on a
disciplinary action as **a name somebody typed**, validated only as non-empty and at most 200 characters.
The entity's own doc comment called it *"an honest substitute for a real e-signature"*.

### The question the task refused to answer for me, answered from the code

HIS-179 bound the HR approver to the authenticated caller, and that was right **because the approver is
the caller**. The block warned that an acknowledgement may not be, and that binding it to the caller
would be *worse* than a typed name. Three facts settle it:

- The route is gated on `hr:disciplinary:write`.
- Exactly **one** seeded role holds that permission: **Employee Relations User**. No employee-facing role
  does, so an employee could not call this route to sign their own action.
- **No client calls it at all** — `disciplinary-cases.service.ts` has no acknowledge method.

**So the caller is HR transcribing a signature taken on paper.** Binding the signatory to the caller would
have put an HR officer on record as having signed an employee's disciplinary action.

### So the shape records both, and the signatory is derived rather than supplied

- **`AcknowledgedByEmployeeId` — who signed.** Taken from the case's own `EmployeeId`. Only one person
  can acknowledge an action: the employee it is about. **Deriving it makes a wrong signatory
  unrepresentable**, where accepting it from the request would only make it checkable — and a
  client-supplied actor is the defect HIS-179 removed.
- **`AcknowledgementRecordedByUserId` — who wrote it down.** The authenticated caller, assigned not
  supplied, which is HIS-179's rule for an actor.

The request now carries **nothing but the action id**: neither identity is the caller's to name.

### Existing rows

Unchanged and not backfilled, as HIS-179 did it. `AcknowledgedBy` (the typed name) stays on the entity,
the table and the DTO; nothing writes it any more. **A free-text name cannot be resolved to an identity
after the fact**, and which of the three fields is populated tells a reader which era a row belongs to.

### Stopping at the acknowledgement, and why the reason is not the one the block expected

The block allowed stopping if `ReportedBy`'s `IsRequired` made the clean shape impossible without a data
migration. **That is not the blocker** — a nullable id beside the required string is exactly what this task
did for the acknowledgement, and it needs no migration of existing data.

**The blocker is that a reporter need not be an employee.** `ReportedBy` is a free-text box on the HR
create form, separate from the employee picker, and nothing in the entity, the configuration or the UI
constrains it to staff. A security guard, a contractor, a visitor or a patient's relative can report an
incident. **A `Guid?` employee reference would be a lossy model of that**, and deciding what a reporter
is allowed to be is a product question, not a refactor. Recorded as a follow-up with the evidence.

### Files

- `backend/src/Core/GreenLand.Domain/Entities/Hr/DisciplinaryAction.cs` —
  `AcknowledgeByEmployee(Guid signatoryEmployeeId, Guid recordedByUserId, DateTimeOffset)`.
- `.../Commands/AcknowledgeDisciplinaryAction/{Command,Handler,Validator}.cs` — the name parameter is
  gone; the handler reads the case for the signatory and `ICurrentUserService` for the recorder.
- `backend/src/Presentation/.../DisciplinaryCasesController.cs` — the route takes **no body**.
- `.../DTOs/DisciplinaryActionDto.cs`, `.../ListDisciplinaryActionsQueryHandler.cs`.
- `backend/tests/.../DisciplinaryAcknowledgementAttributionTests.cs` — new.

Migration: `DisciplinaryAcknowledgementIdentities` — two nullable `uuid` columns on
`hr.DisciplinaryActions`. **Migrations folder 351,228 → 403,218 lines across 11 → 13 files: 67.2 % of
the 600,000 budget, headroom 196,782 — about TWO more migrations before the 500,000 squash trigger.**

Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; `dotnet test` filtered `Disciplinary`
→ **9 passed, 0 failed, 0 skipped** in the Application tests and **35 passed, 0 failed, 0 skipped** in the
Domain tests.

## HIS-188 · Ten places picked a winner by UUID, and nine of them were picking an approver · 2026-09-24

`AuditableEntity.Id` is `Guid.CreateVersion7()`: 48 bits of Unix **millisecond** followed by random
bits. Ordering by it is ordering by creation time at millisecond resolution, and two rows written inside
one millisecond fall through to the randomness.

### The population, re-measured — and the triage rule the task proposed turned out to be the wrong axis

The block counted **76–77** sites from `grep -c "OrderByDescending(.*\.Id)"`. That pattern's greedy `.*`
sweeps in a second, different idiom:

| | count | verdict |
|---|---|---|
| `Id` **is** the ordering key | **57** | the real population |
| `Id` is only a `ThenBy` tiebreak after a real timestamp | **20** | **already correct** |

The block's discriminator was *batch-created is wrong, trickle-created is cosmetic*. Measuring it gave a
better axis. **UUIDv7's random bits are generated once and stored**, so a tie is arbitrary but
**stable** — repeated reads agree and paging is safe. What actually breaks is not display but *choice*:

- **47 sites render a list.** Arbitrary-but-stable order within a tie. Cosmetic. **Left alone.**
- **10 sites pick a single winner** with `First`/`Take(1)`. A tie changes the answer. **Fixed.**

### What the ten were choosing

**Nine are "the last decision on this workflow instance"** — in the HR attendance, compensation (×2),
expense-claim, leave, payroll, privilege and requisition outcome handlers, plus purchase orders — and
each uses it to decide **who an approval is attributed to**. That is the same class of defect HIS-179 and
HIS-180 spent two tasks removing from the HR and inventory approval paths, arrived at from a different
direction.

**The tenth picks the beyond-use date printed on a medication label** from the released preparations of a
compounding order. Its comment said *"the latest by id (v7, time-ordered), since SQLite cannot order by
the timestamp"* — correct about the mechanism, and it is exactly the accommodation HIS-147 warned about.

### A fourth option, which the codebase had already invented

The task offered three: order by the timestamp, keep ordering by `Id`, or keep the correct ordering and
move the assertion to `PostgresFixture`. **All ten sites took a fourth**: materialise the candidate set and
compare the real timestamp **in memory**.

The precedent is `StockReservationFeature.cs:440` — *"The DateTimeOffset comparison is done in memory:
SQLite cannot translate it"* — and the label file already used the same idiom three lines below the site
being fixed. The candidate sets are one workflow instance's decisions and one order's preparations, so
the materialisation costs nothing measurable.

**What it buys over the Postgres route:** the correct ordering, **no production compromise, and no test
that skips.** The block warned that `[RequiresPostgresFact]` reports a skip as a pass and that Verify
cannot prove it. Nothing here skips: the nine handlers stay covered by the existing SQLite integration
tests (**135 passing**).

### SQLite still cannot order a DateTimeOffset — confirmed, not re-derived

As the amendment instructed, taken from HIS-179 forty minutes earlier rather than re-established:
*"it threw `NotSupportedException` on my first run."* The constraint is real today.

### And the estate evidence is inside HIS, not only in the sibling

The 20 already-correct sites order by `CreatedAt` — a `DateTimeOffset` SQLite cannot translate. Checking
six of them (`ListCarePlans`, `ListClinicalAlerts`, `ListDocuments`, `ListDiagnoses`,
`ListEncounters`, `ListLaboratoryResults` — all `ForPatient`): **0 test files each.**

**Where a query is untested it kept the correct ordering; where it is tested on SQLite it was pushed onto
`Id`.** Same repository, same domain types, no other variable — which is HIS-147's conclusion about
bending production code to suit SQLite, visible as a correlation rather than as two incidents.

### Files

- The nine `Features/Workflow/Integration/Apply*OutcomeHandler.cs` lookups.
- `Features/Pharmacy/Dispensing/DispenseLabelFeature.cs` — the beyond-use date.
- `backend/tests/.../Features/Workflow/WorkflowDecisionOrderingTests.cs` — new.

No migration. Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; `dotnet test` filtered
`Ordering|Inbox|Newest` → **31 passed, 0 failed, 0 skipped**; `Workflow|DispenseLabel` → **135 passed,
0 failed, 0 skipped**.

## HIS-187 · Every FHIR route refuses a confidential patient, through the door that already audits them · 2026-09-24

HIS-177 gated `Patient` and said plainly what it left behind: *"a confidential patient's demographics are
protected at the FHIR door and their allergies, diagnoses, encounters and medication requests are not."*
HIS-178 then measured the surface and found the gap was not four routes but **twelve**.

### The population, and what was actually ungated

**13 `*FhirQueryHandler` types plus the summary bundle**, which is HIS-178's reflection guard's own
population. Two were already settled: `Patient` (HIS-177) and `Patient/{id}/summary`, which inherits
the gate because its first delegated send is `GetPatientFhirQuery`. **That left 12 handlers returning a
confidential patient's clinical data to anyone holding the base permission** — vitals, labs, immunisations,
procedures, pathology, imaging, administrations, documents, and the four HIS-177 named.

### The shape chosen: gate and audit are now one call

The task asked for a structural choice and for the reasoning to be recorded. **Twelve explicit gate calls
was the shape rejected** — it is twelve places a thirteenth route can forget, which is exactly the
failure HIS-177's own meta-finding warns about.

What made a better shape available is that **HIS-178 had already made all thirteen handlers call one
method** to record the export. Fusing the check into it gives
`FhirChartAccessAudit.GateAndRecordAsync`: it decides, audits the refusal or the access, and hands back
an `Error?`. **A handler can no longer audit an export without gating it, because there is only one
door.** `GetPatientFhirQueryHandler` collapsed its HIS-177 pair into that same call — same check, same
denial row, same error, one call site instead of two.

**What would have to be true for explicit calls to be better:** if some FHIR route ever needed to audit
an export *without* the confidentiality check — a de-identified or consented-research export, say — the
fusion would be in the way, and the honest response then is a second named door with its own reason, not
an optional parameter on this one.

### The guard was extended, not duplicated

The task said to extend HIS-178's reflection guard if it existed rather than write a second one.
`EveryFhirQueryHandler_TakesTheAuditService_SoNoneOfThemCanExportSilently` now also asserts that **every
method on `FhirChartAccessAudit` whose name ends `RecordAsync` returns `Task<Error>`** — so a future
non-gating door fails the build. That is what carries the twelve handlers: the existing assertion proves
each one takes the audit service, and this one proves the audit service cannot be used without gating.

### Tests, and the trap they avoid

Four new table-driven tests run across **all five original doors** (refused without the tier; served with
it; a `Normal` patient unaffected; `Sensitive` gated as well as `Restricted`), plus one end-to-end
test on a handler from the **expansion family** so neither family rests on construction alone.

Every one uses an **explicitly permissioned caller**. `FakeCurrentUserService.HasPermission` answers
`true` when `GrantedPermissions` is null, so the default caller holds every permission there is and a
refusal test built on it would pass for the wrong reason — the trap HIS-177 caught and named.

**Checked by mutation.** Forcing the gate to never refuse fails **5** tests — the three new refusal tests
and HIS-177's two — while **52 pass**, including every audit test, the 14-of-14 guard and the whole-chart
bundle row. Gate tests fail, surrounding audit tests hold: exactly the split the acceptance asked to see.

### The new boundary, stated as plainly as HIS-177 stated the old one

**Gated at the FHIR door:** every route that returns patient-linked clinical data — Patient, Encounter,
Condition, AllergyIntolerance, MedicationRequest, Observation (vitals and labs), Immunization, Procedure,
DiagnosticReport (pathology and imaging), MedicationAdministration, DocumentReference, and the summary
bundle by inheritance. **Not gated, and out of scope here:** the internal non-FHIR duplicates HIS-177
escalated — 256 files project a patient name or MRN without consulting the tier, which is a policy
question nobody has written down.

### Files

- `backend/src/Core/GreenLand.Application/Features/Emr/Interoperability/FhirChartAccessAudit.cs` — the
  fused door.
- `.../Features/Emr/Patients/PatientConfidentialityGate.cs` — an enum overload, so twelve call sites do
  not each write `.ToString()` to suit the one caller that holds the level as a string.
- `.../Interoperability/FhirExportExpansionFeature.cs` (8 handlers), the four `Queries/Get*Fhir/`
  handlers, and `GetPatientFhirQueryHandler.cs`.
- `backend/tests/.../FhirChartAccessAuditTests.cs`, `.../FhirExportExpansionTests.cs`.

No migration. Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; `dotnet test` filtered
`Fhir|Confidential` → **57 passed, 0 failed, 0 skipped**.

## HIS-186 · Two counts nobody could take from outside the build, and the guards that keep them · 2026-09-24

Two questions had been banked because neither could be answered by grep. Asked of the **built assembly**:

| | estimated from outside | measured by reflection |
|---|---|---|
| Domain events published to nobody | 4 | **5**, of 145 (140 handled) |
| Auditable actions that write an unjoinable row | *unanswerable* | **70**, of 400 |

The event estimate was four of the 58 type names a single-line regex could see — `grep -c` reports **145
lines** for `: IDomainEvent` because most declarations span lines. The audit question could not be asked at
all: **201 files** mention `IAuditableAction` against **255** `EntityId =>` overrides, more overrides than
files, because this codebase puts several commands in one feature file.

### The fifth event is a fourth clinical milestone

The estimate missed `SurgeryCaseBookedDomainEvent`. So the clinical milestones raised to nobody are **four**,
not three: **labour starting, a delivery recorded, a case booked, a case completed**.

**All four are allow-listed, and that is a decision, not a shrug.** What should happen when labour starts —
page the on-call obstetrician, open a partogram, alert neonatal — is a clinical question, and a worker
inventing an answer would ship a workflow nobody asked for. Deleting them would discard deliberate seams.
The task itself put **empty handlers out of scope** for exactly this reason, and the guard has a test
asserting the list is **not empty**, so nobody can "fix" five events with five no-ops.

The fifth, `EmployeePositionChangedDomainEvent`, is **not a gap at all**, and its own doc comment says so:
it is *"purely a technical 'this field changed' signal"* and points at `EmployeeTransferredDomainEvent` for
the business event a real transfer raises. That one **is** handled, so the pair works as documented.

### 70 unjoinable audit rows became 8

A request that overrides neither `EntityId` nor returns a `Result<Guid>` writes a row carrying an action
name, an `EntityName`, and **no id** — not wrong, **unjoinable**. It survives review because it looks
complete and fails only when somebody asks "who changed this record" by the record's id.

**62 gained an override**, each chosen from the command's own shape and its declared `EntityName` rather
than from its name: 55 carry exactly one `Guid`; 7 carry two, where `EntityName` settles which — 
`ConfirmPickCommand` says `PickLine`, so the row is about the line and not the list;
`RemoveConsignmentLineCommand` says `ConsignmentAgreement`, so it is about the agreement the line left.

**8 remain, and a null id is the truthful answer for every one**: a bulk verify names a list of orders, a
sweep names none, an ABC analysis reclassifies everything in the period. Pointing such a row at the first
element of its list would make it *look* joinable while pointing somewhere arbitrary — worse than empty.

### Two new guards, not an extension of HIS-180’s

The task said to extend HIS-180’s reflection guard if one existed. It does — `ApproverIdentityCoverageTests`
— and these are **separate files**, deliberately: the estate already keeps one coverage guard per invariant
(`PermissionCoverageTests`, `FacilityScopeCoverageTests`, `ApproverIdentityCoverageTests`,
`EssIdentityCoverageTests`), and a guard asserting two unrelated invariants cannot be named without an
"and". Same reasoning that declined the `ISystemDispatchedRequest` rider under HIS-180.

Each guard fails **three** ways: the population grows, a listed entry is fixed but left listed, or a listed
entry no longer exists. So the list is a work queue that cannot outlive its reasons.

### Files

- 25 feature files across Inventory and Pharmacy — **62** `EntityId` overrides, two lines each.
- `backend/tests/.../Common/Behaviors/DomainEventHandlerCoverageTests.cs` — new.
- `backend/tests/.../Common/Behaviors/AuditableActionEntityIdCoverageTests.cs` — new.

No migration. Verified: `dotnet build GreenLand.slnx -c Release` 0 errors. The task’s filter
`DomainEvent|AuditLogging|Coverage` → **78 passed, 1 failed, 0 skipped** — and **the one failure is not
this task’s**: it is `FacilityScopeCoverageTests`, red since HIS-156 and escalated since HIS-180, which
this filter is the first Verify to overlap. The four new tests pass. **Both guards shown failing first**:
removing one allow-list entry from each reported `SurgeryCaseBookedDomainEvent` and
`RunAbcAnalysisCommand` by name.

## HIS-185 · The JWT signing secret is now checked for strength, not just for presence · 2026-09-24

Presence was enforced twice — the null check on the bound section, and `JwtSettings` declaring
`Issuer`, `Audience` and `Secret` as `required`, so the binder refuses a present-but-incomplete
section. Nothing checked **length**: a six-character secret started the application normally.

### Why 32

Not taste, and not copied for company: tokens are signed **HS256** (`JwtTokenService`), and
HMAC-SHA256’s key is a 256-bit — 32-byte — quantity. A shorter key is zero-padded to that length, so the
entropy it advertises is not the entropy it has. Both sibling products landed on the same number, which is
corroboration rather than the reason.

**Characters rather than bytes**, deliberately: `Encoding.UTF8.GetBytes` turns a non-ASCII character into
more than one byte, so a secret that passes this check is at least 32 bytes and possibly more. Counting
characters errs toward refusing something acceptable rather than accepting something weak.

**The message names the number** and the length it got, because a failure a deployer cannot act on is the
reason to state it. The test asserts the message, not only the throw.

### A correction to the task’s premise, which its own acceptance asked to be re-checked

The block said *"`appsettings.json` ships `Jwt` with … **NO `Secret` at all**"*, concluded that HIS closes
the still-the-dev-key hole **by omission**, and put a default-value check out of scope on that basis.

**There is a shipped secret**: `appsettings.Development.json` carries
`"dev-only-local-secret-key-do-not-use-in-production-32chars-min"` (62 characters), and `git log -S`
dates it to **2026-08-23**, a month before the block was written — so the survey missed the file rather
than the file changing under it.

What this changes: the hole is closed **by the environment gate**, not by omission —
`appsettings.Development.json` loads only when `ASPNETCORE_ENVIRONMENT=Development`. That is weaker
than "there is nothing to leave behind", and it is exactly the condition the siblings’ default-key guards
exist for. **No default-value check was added**, because the block put it out of scope and one task should
not quietly widen on a premise correction; it is recorded as a follow-up with the evidence instead.

### Files

- `backend/src/Infrastructure/GreenLand.Identity/DependencyInjection.cs` — the check, inline where
  presence is already enforced, plus `MinimumJwtSecretLength` so the check and the message cannot
  disagree. No shared guard was extracted: HIS signs in one place, and CuraTrack’s resolver exists because
  it has two services that sign.
- `backend/tests/GreenLand.API.Tests/Configuration/JwtSecretStrengthTests.cs` — new. **These live in the
  API test project** because `GreenLand.Application.Tests` does not reference `GreenLand.Identity`;
  the task’s Verify filter therefore cannot see them, and both runs are reported.

No migration. Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; the task’s filter
`Jwt|Token` on the Application tests → **15 passed, 0 failed, 0 skipped**; the whole
`GreenLand.API.Tests` project → **45 passed, 0 failed, 0 skipped** (38 before, 7 new).
**Checked by mutation**: disabling the length branch fails the three short-secret cases and leaves the
four others green — including the 32-character boundary, which is where an off-by-one would hide.

## HIS-184 · A malformed passkey ceremony is now a 400 naming the field, not a logged exception · 2026-09-24

Both complete-ceremony commands validated a browser-supplied JSON payload with `.NotEmpty()` and nothing
else, then deserialized it. `ExceptionHandlingBehavior` logs and rethrows, so bad input became a
`LogError` and a **500** where the honest answer is a **400 naming the field**. Same shape as HIS-163’s
`ConditionJson`, one endpoint over.

### Measured: the severity ordering in the task was inverted

The task led with the `[AllowAnonymous]` **login** route and called registration *"the milder twin"*
because it needs a signed-in caller. Read at the lines, it is the other way round:

- **Login already refused a malformed body.** `CompletePasskeyLoginCommandHandler` wrapped its own parse
  in `catch (Exception)` and returned its invalid-challenge failure — a **401**, not a 500. What could
  still reach the library’s deserialize was a *well-formed* body with a **wrongly typed** field, and only
  from a caller holding a live challenge token whose `id` matched one of that user’s own credentials.
- **Registration had no guard at all.** Its handler catches `InvalidOperationException` only, and
  `JsonSerializer.Deserialize` throws `JsonException` — straight past that catch, into the logging
  behaviour, out as a 500. **Any** malformed body did it, from any signed-in caller.

Both are fixed, and the rate limiter the task credited is real: `CredentialRateLimiting` caps the noise
at the rate it caps password guessing either way.

### Which parser the validator uses, and why it is the one the service needs

The acceptance asked this explicitly, because a validator using a *different* parser moves the failure
instead of removing it.

**The validator and the handler now share one reader**, `WebAuthnResponseReader`. It is literally the
handler’s old private `ExtractCredentialId` — same `System.Text.Json` parse, same base64url decode —
moved out and asked at the boundary as well. So a payload that passes validation decodes to the same bytes
the handler will use; it cannot pass and then fail there.

**The service is a different matter, and the reason is a layering rule rather than an oversight.**
`WebAuthnService` deserializes into `Fido2NetLib`’s own response types, and the Application layer
**does not reference Fido2NetLib** — `IWebAuthnService`’s doc comment makes that a rule and the login
handler repeats it. A validator in the Application layer therefore *cannot* call the library’s parser. What
it does instead is pin **the shape that parser requires**: every field the library reads must be present
and must be a JSON string. `System.Text.Json` throws only for malformed JSON or a value it cannot
convert, so a payload satisfying this cannot make the library’s deserialize throw — the property the fix
needs, reached the only way the layering allows. A test asserts the refused payloads **never reach the
service at all**.

### The other half of the acceptance: nothing is logged

A fix that returned a 400 while still logging an exception would only have moved the symptom. The tests
register a **capturing logger provider as the container’s only provider**, so every `ILogger` in the
pipeline — including `ExceptionHandlingBehavior`’s — writes into it, and assert **no entry at or above
`LogLevel.Error`**. That is how "no LogError" was confirmed rather than assumed.

### Files

- `backend/src/Core/GreenLand.Application/Features/Shared/WebAuthn/WebAuthnResponseReader.cs` — new; the
  one reader, for both ceremonies.
- `.../WebAuthn/WebAuthnJsonRules.cs` — new; the shared validator rules, in HIS-163’s shape.
- `.../CompletePasskeyLogin/CompletePasskeyLoginCommandValidator.cs`,
  `.../CompletePasskeyRegistration/CompletePasskeyRegistrationCommandValidator.cs`.
- `.../CompletePasskeyLogin/CompletePasskeyLoginCommandHandler.cs` — the private parser is gone; it asks
  the shared reader, so the two layers cannot drift.
- `backend/tests/.../Features/Shared/WebAuthn/PasskeyCeremonyPayloadValidationTests.cs` — new, and the
  **first coverage either ceremony payload has had**.

No migration. Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; `dotnet test` filtered
`Passkey|WebAuthn` → **15 passed, 0 failed, 0 skipped**; `Auth|Validation` → **223 passed, 0 failed,
0 skipped**; `GreenLand.API.Tests` → 38 passed, 0 failed, 0 skipped. **Checked by mutation**: putting
both validators back to `.NotEmpty()` fails **13 of the 15** — the two survivors being the well-formed
control and the reader-identity test, which is what those two are for.

## HIS-183 · Every multi-lock site in inventory now takes its locks in one order · 2026-09-24

Nine sites acquired inventory advisory locks in a loop without fixing the sequence. Two operations each
holding the other’s next lock wait forever; the only defence is that every caller asks for the same pairs
in the same order.

### The census, re-run from the same script after the change

| | before | after |
|---|---|---|
| Lock acquisitions in `GreenLand.Application` | 37 in 22 files | 37 in 22 files |
| Single-lock (cannot deadlock with itself) | 19 | 19 |
| Multi-lock through `AcquireAllAsync` (sorted by construction) | 4 | 4 |
| Multi-lock in a loop | 13 | 13 |
| **…of those, unsorted** | **9** | **0** |

The nine: `PickingFeature` ×2, `ProcedureDemandFeature`, `QualityInspectionFeature`,
`ProductRecallFeature` ×2, `StockTransferFeature` ×2, `SupplierReturnFeature` — exactly the list the
task named, confirmed by my own run rather than inherited.

### Which order was chosen by whom, since that is how the remainder should be ranked

- **Client-submitted order (2)**: both `StockTransferFeature` sites walked `request.Lines`. Two users
  dispatching the same transfer lines in opposite sequences is enough — no load spike, no unlucky query
  plan, just two people doing an ordinary thing in a different order. **Taken first**, and the one with a
  behavioural test.
- **Database read order (7)**: the rest walk collections loaded from EF. Still a real hazard — nothing
  promises two reads return rows in the same order — but it needs luck rather than a second user.

### A tenth site, which the census found and the task had not

`ExpireStaleReservationsCommandHandler` **was** sorted — by `ItemId` then `WarehouseId`, **the opposite
key order from every other site**. Self-consistent, so two sweeps were safe from each other; but the sweep
spans many warehouses, so a sweep and a receipt touching the same two pairs could still each hold the lock
the other wanted. **Sorted is not the same as sorted the same way**, and a census that counts
sorted-vs-unsorted cannot see it. It now goes through the shared helper.

### One rule, two shapes

HIS-162 extracted `AcquireAllAsync` for handlers that take every lock up front. These nine acquire
**inside** the loop — lock a line, do that line’s work, move on — and converting them to up-front
acquisition is explicitly a different task. So the helper gained `InLockOrder`, the same ordering for a
caller that keeps its loop. **Interleaved acquisition is exactly as safe as up-front acquisition provided
the sequence is fixed**, because these locks are transaction-scoped: nothing is released mid-loop, so a
loop that acquires in a fixed order can never hold what an identical loop is waiting for.

Eight sites lock one warehouse and vary the item; `ProductRecallFeature` is the mirror image, one item
across many warehouses. Both are the same canonical sequence — warehouse, then item — restricted to what
actually varies, which is why one helper covers both without a case analysis.

### Files

- `backend/src/Core/GreenLand.Application/Features/Inventory/Common/ConcurrencyLockOrdering.cs` —
  `InLockOrder`; `AcquireAllAsync` now sorts through it too, so there is one implementation of the order.
- `Picking/PickingFeature.cs`, `ProcedureTemplates/ProcedureDemandFeature.cs`,
  `QualityInspections/QualityInspectionFeature.cs`, `Recalls/ProductRecallFeature.cs`,
  `StockTransfers/StockTransferFeature.cs`, `SupplierReturns/SupplierReturnFeature.cs` — the nine sites.
- `Reservations/StockReservationFeature.cs` — the tenth, re-keyed to the canonical order.
- `backend/tests/.../Features/Inventory/StockTransferLockOrderingTests.cs` — new; dispatch and receive,
  each submitted in two opposite line orders, comparing the sequences the handler asked to lock.

No migration. Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; `dotnet test` filtered
`StockTransfer|Picking|Concurrency` → **44 passed, 0 failed, 0 skipped**. **Checked by mutation**:
removing `InLockOrder` from the two transfer sites fails both new tests.

## HIS-182 · A costed movement now reaches the ledger whoever moved the stock, and a re-driven message can finally post · 2026-09-24

Inventory’s bridge into the general ledger sent `CreateJournalEntryCommand`, which is gated on
`billing:journal-entries:write`. The in-process publisher re-raises an integration event **inside the
triggering request’s scope**, so that command ran **as whoever moved the stock**.

### Measured: no seeded role can post to the ledger at all

The block reported that `Storekeeper` holds no `billing:` permission. Parsing every role grant in
`IdentitySeeder` this cycle gives a blunter answer: **28 seeded roles, and not one holds a single**
`billing:` **permission** — the 66 billing codes exist in the catalogue and are held by nobody but
`Administrator`. Three roles can raise a costed movement (`Storekeeper`, `Receiving & QA Inspector`,
`Inventory Controller`) and **the overlap with journal-entry write is empty**. So the severity is not
partial: **every costed movement raised by any non-administrator was refused at the ledger door** and
logged as a rejected posting.

### And the recovery path could never have worked

HIS-155/156 shipped `MarkForRedelivery` as the button for exactly those rows. The dispatcher is a
`BackgroundService` with no `HttpContext`, and `CurrentUserService.IsAuthenticated` reads
`HttpContext?.User?.Identity?.IsAuthenticated ?? false` — so **every re-drive failed**
`Auth.Unauthenticated`, for every message and every user. The row moved to `Pending`, the dispatcher
picked it up, authorization refused it, and the operator saw the movement still unposted with no new
information.

### The fix is the pattern this repository already ships

A second, internal command — `CreateSystemJournalEntryCommand` — carrying `ISystemDispatchedRequest` and
no permission, with the drafting rule underneath it and `CreateJournalEntryCommand` reduced to a
permission-gated delegator that supplies the caller as the drafter. Exactly the shape of
`ExpireStaleReservationsCommand` beside `RequestReservationExpirySweepCommand`.

**What was deliberately not done.** Marking `CreateJournalEntryCommand` itself system-dispatched would
take authorization off the **human** path, which is the opposite of the intent — HIS-157 has just finished
building maker-checker around it. Granting `Storekeeper` the billing permission would hand warehouse
staff the ability to write journal entries by hand, which is the separation maker-checker exists for. A
test asserts the human endpoint **still refuses** a storekeeper with `Auth.Forbidden`.

`CreatedByUserId` is a parameter rather than a read of the current user, and the bridge passes **null**:
nobody drafted an automated posting, `JournalEntry`’s own doc comment says null is right for a
system-derived entry, and recording the storekeeper as maker would leave maker-checker comparing an
approver against a person who never made a decision.

### Why every existing test passed throughout

`InventoryCostToJournalHandlerTests` passes a `RecordingSender` — a double that captures the command and
returns success **without running the MediatR pipeline**. The refusal happens in `AuthorizationBehavior`,
which that double replaces. **A test that bypasses the behaviour that refuses the call is the reason this
shipped**, and that sentence is worth more than the fix. The new tests build the real pipeline and use a
**storekeeper-shaped principal**; an admin-shaped one (the fake’s default holds every permission) is
precisely what hid it, and one test keeps that control in place to show the two principals disagreeing.

### Also: a fallback that argued against its own comment

Three lines above the send, the currency fallback ended `?? "USD"` directly beneath a comment rejecting
*"a hardcoded code that may not even exist in this deployment’s chart of currencies"*. It was also dead:
it fires only when no base currency is configured, and the handler it feeds refuses that state twice
over. It now refuses here instead, with the same named reason its six sibling handlers use — because
"finance has not set up the chart of currencies yet" is a configuration gap to report, not a currency to
invent.

### Files

- `backend/src/Core/GreenLand.Application/Features/Billing/JournalEntries/Commands/CreateSystemJournalEntry/`
  — new: the system-dispatched command and the handler that now holds the drafting rule.
- `.../Commands/CreateJournalEntry/CreateJournalEntryCommandHandler.cs` — a delegator that adds the
  caller as drafter; the command itself is unchanged and still permission-gated.
- `.../Features/Billing/InventoryPosting/InventoryCostToJournalHandler.cs` — sends the internal command;
  the `?? "USD"` fallback is gone.
- `backend/tests/.../InventoryPosting/InventoryCostToJournalAuthorizationTests.cs` — new; the real
  pipeline, a storekeeper principal, and the dispatcher’s no-HttpContext shape.
- `backend/tests/.../TestDoubles/RecordingSender.cs` — records the new command, and its doc comment now
  says what it cannot see.

No migration. Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; `dotnet test` filtered
`InventoryCostToJournal|Outbox|Authorization` → **60 passed, 0 failed, 0 skipped**, and
`JournalEntry|PermissionCoverage|Billing` → **381 passed, 0 failed, 0 skipped** (the permission-coverage
guard is what would object to a request that is neither gated nor declared system-dispatched).
**Checked by mutation**: pointing the bridge back at `CreateJournalEntryCommand` fails exactly the two
acceptance tests — the storekeeper one and the re-drive one — and leaves the two control tests green.

## HIS-181 · Taking the inventory lock outside a transaction now fails loudly instead of protecting nothing · 2026-09-24

`IInventoryConcurrencyLock` said *"Must be called from inside an open DB transaction — the lock is
released automatically when that transaction ends."* The implementation checked nothing. **The comment was
the whole control.**

### Why four lines, when nothing was broken

**Nothing was broken, and that is stated first.** Measured this cycle: **37 lock acquisitions across 22
files** — 33 direct `AcquireAsync` calls (one of them inside HIS-162’s `AcquireAllAsync` ordering
helper), plus the 4 handler sites that go through that helper. All are reached through MediatR commands;
`TransactionBehavior` wraps every `IBaseCommand`; and the only two `ISkipTransaction` implementors are
`LoginCommand` and `RefreshAccessTokenCommand`, neither of which touches inventory. No `AcquireAsync` sits
in a query handler, a hosted service or a background job.

*(The task block measured 35 across 20 files and TASKS.md’s prose said 36. The difference is HIS-162’s
ordering helper, which landed after that count was taken; the shape of the answer is unchanged.)*

What makes the guard worth it is **the shape of the failure if that stops being true**.
`pg_advisory_xact_lock` outside an explicit transaction runs in its own implicit one, so it **acquires and
releases within the same statement**. The call *succeeds*. The caller then walks its read-decide-write
believing it is serialised and **nothing reports a problem** — no exception, no log line, no failing test.
The symptom is an occasional overdrawn stock balance under concurrency, the hardest class of bug to
attribute back to its cause. And the safety is **non-local**: a future command implementing
`ISkipTransaction` — a reasonable thing to do for work that must survive a rollback — that touches
inventory anywhere in its handler silently loses the lock, while none of the call sites can see the
property they depend on.

### The message states the consequence, not the rule

> An inventory concurrency lock must be taken inside a transaction; a transaction-scoped advisory lock
> taken outside one is released the moment its own statement ends, so it would protect nothing and the
> caller's read-decide-write would proceed unserialised.

A guard whose message only says *"must be inside a transaction"* reads like ceremony and gets deleted by
the next person who trips it. **The test asserts the message**, not merely that something was thrown.
Ported from `MyVilla.Infrastructure/Workflows/ResourceLock.cs`, which guards the same mechanism.

**Both overloads are guarded**, not just the item/warehouse one the task quoted: the single-`bigint`
record lock added by HIS-161 is a second code path into the same mistake.

### It immediately caught 34 tests whose serialisation was imaginary

Two rounds, both found by running the **whole** project rather than the block’s filter.

**Three, directly.** `ReservationNumberTests.ThePharmacyKey_NoLongerOverflowsTheColumn`,
`ReservationNumberTests.ReplayingThatKey_FindsTheSameHold_RatherThanPlacingASecond` and
`ShortageProjectionTests`' reserve helper each called `InventoryStockGateway.ReserveAsync` **directly**,
so nothing opened the transaction `TransactionBehavior` opens in production.

**Thirty-one more, through one duplicated helper.** Six Postgres-backed query-side classes — consumption
trend, stock movement by warehouse, top consumed items, the issues list, item movement analysis and
warehouse shortages — each **built a** `PostInventoryTransactionCommandHandler` **by hand** and called
`Handle` to seed ledger rows. Eight copies of the same four lines, and every one of them outside a
transaction.

They were all green, they were all asserting the right things, and **the lock they took protected
nothing**. The three direct callers now run inside `ExecuteInTransactionAsync`; the eight copies are
replaced by one helper, `PostgresLedgerPosting.PostLedgerTransactionAsync`, which wraps the post the way
production wraps the command — so the next read-side test that needs ledger rows cannot reintroduce this
one convenience method at a time.

**This is the guard paying for itself on the day it landed**, and it sharpens the answer to "was the
invariant really held everywhere": in production yes, in 34 tests no.

### Files

- `backend/src/Infrastructure/GreenLand.Persistence/InventoryConcurrencyLock.cs` —
  `EnsureInTransaction()` on both overloads.
- `backend/tests/.../Features/Inventory/InventoryConcurrencyLockGuardTests.cs` — new. Outside a
  transaction both overloads throw and the message explains the consequence (SQLite is enough: the guard
  throws before any SQL is sent); inside one, on real PostgreSQL, nothing changed.
- `backend/tests/.../Reservations/ReservationNumberTests.cs`,
  `backend/tests/.../Pharmacy/ShortageProjectionTests.cs` — the three direct call sites.
- `backend/tests/.../TestDoubles/PostgresLedgerPosting.cs` — new; the one posting helper that gets
  the transaction right, replacing eight hand-built handlers across six files.

No migration. Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; `dotnet test` filtered
`InventoryConcurrency|InventoryStock` → **2 passed, 0 failed, 0 skipped**, and the wider
`Reservation|ConcurrencyLock|ThroughPipeline|OutpatientPrescription|ShortageProjection|InventoryStock` →
**78 passed, 0 failed, 0 skipped**; and the six repaired classes → **43 passed, 0 failed, 0 skipped**.
**Checked by mutation**: commenting out both `EnsureInTransaction()`
calls makes the new test fail and leaves the inside-a-transaction one green, so the mutation hit the
guard and nothing else.

## HIS-180 · The approver guard can now see absence, and two approvals that recorded nobody now record somebody · 2026-09-24

`ApproverIdentityCoverageTests` selected its population with
`.Where(t => t.GetProperty("ApproverId", typeof(Guid)) is not null)` — **commands that already carry the
thing it checks.** A command with no approver at all was outside its population by construction, and always
had been. **A search keyed on the remedy cannot measure the problem.**

### The new guard asks whether the approver is recorded, not whether it is declared

For every `Approve*Command` implementing `IRequirePermission` (**20 of them**, measured by reflection), one
of two shapes must hold:

- the command implements `IRequireCallerAsApprover`, so `ApproverIdentityBehavior` refuses a wire-supplied
  `ApproverId` that is not the caller's; **or**
- its handler takes `ICurrentUserService`, so the approver is **assigned** from the authenticated principal.

**The second shape is why the guard is not written the obvious way.** "Fails when the command carries no
typed approver" would have made `ApproveDisciplinaryActionByHrCommand` — the command HIS-179 fixed by
*removing* its approver field — the first offender it reported. A guard that pushes commands toward carrying
a client-supplied identity would argue against the fix it exists to protect.

### The census's six was really four, and that is the interesting part

HIS-157's census found **7 commands with no approver** (one since fixed). Under a criterion that asks whether
the approver is *recorded* rather than *declared*, **two of the six were never offenders**:
`ApproveDisposalRequestCommand` and `ApproveLasaGroupCommand` already assign it from
`ICurrentUserService` in their handlers. The census counted **command shapes**, and after HIS-179 the
absence of an approver field is the *correct* shape, not the defect.

So the known-gap list is **4 → 3**, not 6 → 4:

| Command | Why it is still listed |
|---|---|
| `ApprovePurchaseOrderCommand` | **Fixed here.** |
| `ApproveStockTransferCommand` | `StockTransfer` has no approver column to write to. |
| `ApproveDepartmentRequisitionCommand` | Same shape, same gap. |
| `ApproveCallBackEventCommand` | `CallBackEvent` has no approver field; the handler takes only `IUnitOfWork`. |

The list is **names with reasons**, and the guard also fails when a listed name *stops* being an offender —
so an entry cannot outlive the problem it excuses. It is a work queue, not an amnesty.

### Purchase orders now record who approved them

`PurchaseOrder.Approve()` took no arguments and the aggregate had no approver field, so **approving an order
committed money to a supplier and left only `LastModifiedBy` — a username, overwritten by the next edit.**
The absence was the more conspicuous for sitting beside `PurchaseOrderAmendment.AmendedByUserId`: the
aggregate already recorded who *amended* an order.

`ApprovedByUserId`/`ApprovedAt` are now stored. The interactive handler **refuses an unauthenticated
caller**; the **workflow-replay** path passes the actor from the recorded `WorkflowApprovalDecision`, the
same lookup `ApplyCompensationWorkflowOutcomeHandler` does, and stays null when a definition auto-approved
with no human actor — **an honest null beats a fabricated approver.**

### Disposals: the gap was the null, not the command

`ApproveDisposalRequestCommand` already assigned the approver from the caller. What it did not do was refuse
when there was no caller: `DisposalRequest.Approve` accepts a `Guid?`, so an unauthenticated caller could
**authorize an irreversible destruction with nobody recorded against it.** It now refuses.

### Self-approval was NOT introduced, per command

- `ApprovePurchaseOrderCommand`: **no drafter exists to compare against** — `PurchaseOrder` has no
  `CreatedByUserId`, only `AuditableEntity`'s username. The rule is not expressible today.
- `ApproveDisposalRequestCommand`: a drafter **does** exist (`RequestedByUserId`), and the handler's own doc
  comment already claims *"the person who wants stock gone should not be the only person who agrees it should
  go"* — enforced today only by requiring a **different permission**, which the same person can hold. The
  comparison is three lines away, but it is a product decision and inventing it here was out of scope.
  Recorded as a follow-up rather than shipped.

### Files

- `backend/src/Core/GreenLand.Domain/Entities/Inventory/PurchaseOrder.cs` — `ApprovedByUserId`,
  `ApprovedAt`, `Approve(Guid?, DateTimeOffset)`.
- `.../PurchaseOrders/Commands/ApprovePurchaseOrder/ApprovePurchaseOrderCommandHandler.cs`,
  `.../Workflow/Integration/PurchaseOrder/ApplyPurchaseOrderOutcomeHandler.cs`,
  `.../Inventory/Disposals/DisposalRequestFeature.cs`, `Persistence/Seed/InventorySeeder.cs`.
- `backend/tests/.../Common/Behaviors/ApproverIdentityCoverageTests.cs` — the absence guard and the list.
- `backend/tests/.../Features/Inventory/ApprovalAttributionTests.cs` — new; both approvals, two callers
  each, plus the two refusals. A constructor parameter proves a dependency, not a call, which is why the
  reflection guard is not the only evidence.
- 23 test files had `Approve()` call sites updated (**44** of them) — mechanical, and the receiver names
  were matched so `JournalEntry.Approve()` was never touched.

Migration: `20260924031348_PurchaseOrderApprover` — two nullable columns on `inventory.PurchaseOrders`.
Migrations folder **299,244 → 351,228 lines across 9 → 11 files (58.5 % of the 600,000 budget, headroom
248,772)**, still below the 500,000 squash trigger — but that is roughly **three more migrations** of room.

Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; `dotnet test` filtered
`ApproverIdentity|PurchaseOrder|Disposal` → **112 passed, 0 failed, 0 skipped**; Domain tests filtered
`PurchaseOrder` → 36 passed, 0 failed, 0 skipped; `Migration` guards → 21 passed, 0 failed, 0 skipped.
**The guard was shown failing first**: with `ApproveCallBackEventCommand` removed from the list it reported
that command by name; the natural pre-fix failure named `ApprovePurchaseOrderCommand`.

## HIS-179 · The HR approver of a disciplinary action is now the person who approved it · 2026-09-24

`ApproveDisciplinaryActionByHrCommand` took `string ApprovedBy` — **the approver's name, typed by whoever
called the endpoint.** The handler passed it to the entity unchanged, and the validator asked only that it
be non-empty and at most 200 characters. **Any caller holding `hr:disciplinary:write` could record any
person as having signed off a disciplinary action**, and the audit row would agree with them.

That is not a missing field. It is a **supplied** one, which is the worse half of the same problem: the
record was not empty, it was confidently wrong. And `DisciplinaryAction`'s own doc comment promised *"real
HR sign-off"* — the word "real" was the only thing asserting the control.

### Assigned, not validated

Twelve HR commands carry an `ApproverId` on the wire and have `ApproverIdentityBehavior` refuse it when it
is not the caller's own. That closes the hole, and it was the obvious thing to copy. **This does the
stronger thing instead: the field is gone from the command**, and the handler reads the approver from
`ICurrentUserService` at the point of use.

The difference matters because a validated client-supplied actor is still a client-supplied actor — the
behaviour's own doc comment lists the callers that bypass the pipeline by design, and every one of them is
a place where the field could be filled in by hand. A field that does not exist cannot be filled in.

### What happens to rows approved before this

**Nothing, deliberately.** `HrApprovedBy` (the typed name) is kept and `HrApprovedByUserId` is added
alongside it as a nullable column; **there is no backfill**, because a free-text name cannot be resolved to
a user id without guessing, and a guessed approver is exactly the defect being fixed. Nothing writes the
name column any more, so **which of the two fields is populated tells a reader which era a row belongs
to** — and the old rows are precisely the ones whose approver cannot be trusted. Both fields are on the
list DTO for that reason.

### Files

- `backend/src/Core/GreenLand.Domain/Entities/Hr/DisciplinaryAction.cs` — `ApproveByHr(Guid, DateTimeOffset)`;
  a `Guid` so "whatever name was typed" is not expressible in the signature either.
- `.../ApproveDisciplinaryActionByHr/{Command,Handler,Validator}.cs` — the parameter is gone; the handler
  takes `ICurrentUserService` and refuses an unauthenticated caller rather than storing `Guid.Empty`.
- `backend/src/Presentation/.../DisciplinaryCasesController.cs` — the approve route takes **no body**;
  `ApproveActionRequest(string ApprovedBy)` is deleted.
- `.../DisciplinaryActionDto.cs`, `ListDisciplinaryActionsQueryHandler.cs` — the read side returns both.
- `frontend/his-hr/src/app/disciplinary-cases/*` — the **free-text "Approved by" box is removed** (it was
  the surface the defect was reachable through); the confirm step stays, because a disciplinary sign-off
  should not be one stray click. New key `disciplinaryCases.detail.approveAsSignedIn` in both catalogues.
- `backend/tests/GreenLand.Application.Tests/Features/Hr/DisciplinaryManagement/DisciplinaryHrApprovalAttributionTests.cs`
  — new. Two different authenticated callers approve two actions and the stored approvers differ; a
  removed parameter proves almost nothing on its own.

Migration: `20260924024547_DisciplinaryActionHrApproverUserId` — one nullable `uuid` column on
`hr.DisciplinaryActions`. Migrations folder **247,281 → 299,244 lines across 9 files (49.9 % of the
600,000 budget, headroom 300,756)**, under the 500,000 squash trigger.

Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; `dotnet test` filtered `Disciplinary` →
**5 passed, 0 failed, 0 skipped** in the Application tests and **35 passed, 0 failed, 0 skipped** in the
Domain tests; migration guards `Migration` → 21 passed, 0 failed, 0 skipped;
`nx run-many -t lint test build -p his-hr` green.

## HIS-178 · Every FHIR read route leaves a trace, and a whole-chart export says that it was one · 2026-09-24

HIS-152 gave the FHIR door an audit trail and reported five routes done. **There were fourteen query
handlers behind twelve routes**, and the nine it missed included
`GetPatientSummaryBundleQuery` — **the entire patient chart in one call, exported with no trace at all.**

### The count, and how it was measured

**12 HTTP routes, 14 query handlers.** Measured two ways, neither of them by reading a comment: the twelve
from the `[HttpGet]` actions on `InteroperabilityController`, the fourteen from a reflection guard in the
test suite that enumerates every `*FhirQueryHandler` type in the application assembly plus the bundle.

The two numbers differ legitimately: `Observation/{id}` serves **vital signs or a lab result** and
`DiagnosticReport/{id}` serves **a pathology report or an imaging study**, so two routes multiplex four
handlers.

**Why HIS-152 got five.** The five original handlers each live in their own `Queries/<Name>/` folder; the
nine share one file. A per-directory survey answered a question about routes. The guard is written by
reflection for that reason — `Assert.Equal(14, handlers.Count)` fails when the fifteenth handler is added
without an audit call, and it cannot be fooled by where the file sits.

### The whole-chart row is the one that matters

`GetPatientSummaryBundleQueryHandler` now writes a single row with
`{"door":"fhir","resourceType":"Bundle","scope":"whole-chart","entryCount":N}`, **after** the bundle is
built, so the count is what actually left rather than what was requested.

It is a row of its own **on top of** the per-resource rows, because *"somebody exported this patient's
entire chart"* and *"somebody read four of their lab results"* are not the same event, and an investigator
reading a scatter of per-resource rows cannot tell which happened.

The bundle needed no gate of its own: its first send is `GetPatientFhirQuery`, which HIS-177 gated, so a
caller without `emr:patients:restricted:read` is refused the whole bundle at its first entry — which is
the argument for putting a rule in one place rather than at each route.

### The stale count was deleted, not corrected

`InteroperabilityController`'s doc comment said *"Only 5 resources are mapped"* while mapping twelve, and
HIS-152's scope was set from that sentence. **A comment that counts things is a comment that goes stale
silently**, so the honest replacement is not a corrected number but **no number**: the action list below it
is the list, and it cannot disagree with itself. The one caveat a reader cannot see from the actions — the
Observation/DiagnosticReport multiplexing — stays.

### Files

- `backend/src/Core/GreenLand.Application/Features/Emr/Interoperability/FhirExportExpansionFeature.cs` —
  eight single-resource handlers take `IAuditService`/`ICurrentUserService` and record; the bundle handler
  writes the whole-chart row.
- `.../Interoperability/FhirChartAccessAudit.cs` — gained `ConfidentialityOfAsync`, the shared
  confidentiality lookup. Eight hand-written copies of that subquery would be eight chances to record a
  **sensitive** access as an ordinary one, which is worse than a missing row because the trail then looks
  complete.
- `backend/src/Presentation/GreenLand.API/Controllers/Emr/InteroperabilityController.cs` — the count is gone.
- `backend/tests/.../Emr/Interoperability/FhirExportExpansionTests.cs` — the 14-of-14 reflection guard, one
  handler end to end (a constructor parameter proves the dependency exists, not that it is used), a
  missing-resource case (a probe is not a chart access), and the whole-chart row.

No migration. Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; `dotnet test` filtered
`Fhir|Audit` → **80 passed, 0 failed, 0 skipped**.

## HIS-177 · A patient refused at the internal door can no longer be exported through the FHIR one · 2026-09-24

HIS-149 made `GetPatientByIdQueryHandler` **refuse** a `Sensitive` or `Restricted` patient to a caller
without `emr:patients:restricted:read`. `GetPatientFhirQuery` was gated on the base `emr:patients:read`
alone, so **a caller refused at `/api/v1/emr/patients/{id}` could export the same patient at
`/api/v1/emr/fhir/r4/Patient/{id}`** — and, since HIS-152, with an audit row recording that they had.

Same patient, same session, same permission set, different URL. **The bypass existed for one day**, because
HIS-152's block predated HIS-149 and the refusal shipped the same session.

### The rule now has one home, which is the actual fix

The check, the denial audit and the error moved into `PatientConfidentialityGate`, and **both doors call it**.
Leaving the rule inline in one handler and adding a copy to the other would have been the thing that caused
this: a rule with no single home is a rule the second door does not have. HIS-176 fixed the same shape one
surface over a task earlier — a palette that redacted a patient by name and disclosed them by medication.

The refusal metadata now names the door (`"door":"fhir"`), so **"refused at the internal API, tried at FHIR"
is answerable from the trail** — which is the question that made the gate necessary in the first place.

### The test that pinned the old behaviour was replaced, not renamed

`TheReadStillReturnsTheResource_BecauseThisTaskAuditsRatherThanGates` asserted the truth HIS-152 shipped: the
FHIR door audited a confidential patient **and returned them**. That truth is now false.

**Replaced rather than renamed**, deliberately: its assertion *inverted* — it expected success and the answer
is a refusal — so a rename would have hidden that the behaviour changed rather than the wording.
`AConfidentialPatient_IsRefusedAtTheFhirDoorToo_NotOnlyAtTheInternalOne` takes its place, with three more:
the refusal is audited as a failure naming the door, a caller **with** the tier still gets the resource and is
still audited, and a `Normal` patient is unaffected.

### One test-harness trap worth recording

`FakeCurrentUserService.HasPermission` returns **true when `GrantedPermissions` is null**, so the default
caller in that file holds every permission there is. A gate test written against it **passes for the wrong
reason**. The new tests spell their permissions out, which is also the honest thing for a test about a
permission.

### Whether any other FHIR route returns confidential patient data on the base permission

**Yes — all four of the others, and this task did not fix them.**

| Route | Permission | Gated on the tier? |
|---|---|---|
| `Patient` | `emr:patients:read` | **yes, as of this task** |
| `AllergyIntolerance` | `emr:allergies:read` | no |
| `Condition` | `emr:diagnoses:read` | no |
| `Encounter` | `emr:encounters:read` | no |
| `MedicationRequest` | `emr:medications:read` | no |

**Each of the four already fetches the patient's `ConfidentialityLevel`** — HIS-152 needed it for the audit
branch — so the gate is a three-line addition per handler, with no new query. Scope here was
`GetPatientFhirQuery`'s authorisation, so they are escalated rather than folded in: **after this task a
confidential patient's demographics are protected at the FHIR door and their allergies, diagnoses, encounters
and medication requests are not.** The asymmetry is narrowed, not closed, and saying so is the point.

### Files

`Features/Emr/Patients/PatientConfidentialityGate.cs` (new),
`Features/Emr/Patients/Queries/GetPatientById/GetPatientByIdQueryHandler.cs` (now calls the gate; behaviour
unchanged), `Features/Emr/Interoperability/Queries/GetPatientFhir/GetPatientFhirQueryHandler.cs`,
`tests/.../Features/Emr/Interoperability/FhirChartAccessAuditTests.cs`. **No migration.**

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Fhir|FullyQualifiedName~Confidential"` — **Failed: 0, Passed: 48, Skipped: 0.**

**Checked by mutation, as the acceptance required ("a test that fails before the change"):** with the gate's
branch disabled — the pre-HIS-177 behaviour — **both new gate tests fail**, and the six audit tests around
them still pass, which is how I know the mutation hit the gate and nothing else.

## HIS-176 · The command palette no longer redacts a confidential patient by name and discloses them by medication · 2026-09-24

HIS-149 shipped the confidentiality treatment on three patient read paths. `PharmacyOrderSearchProvider` is
the **fourth**, it sits **in the same file as the third**, and it put `Patient.FirstName`, `LastName` and `Mrn`
into the title and subtitle of every open pharmacy order under `pharmacy:orders:read` with no check at all.

**So the palette redacted a confidential patient when you searched for the patient, and handed over the same
patient's name and MRN when you searched for their medication** — same palette, same session, same permission.
A user who sees the redaction reasonably concludes the palette respects confidentiality, which is why **a
partial fix that looks complete is worse than the gap it closed: it removes the reader's reason to doubt.**

### The treatment, matched to the right sibling

The two shipped treatments genuinely differ, so this was a choice rather than a copy.
`SearchPatientsQueryHandler` **keeps the name the searcher typed** and drops the other identifiers;
`PatientMedicationProfileSearchProvider` **replaces the title outright**. This path follows the palette
sibling: the palette fires on keystrokes across every module at once, so a hit's title is read by somebody who
did not necessarily type a patient's name at all.

The hit is **redacted, not removed**, and **scored identically either side of the branch** — a hit that
disappeared would disclose the patient's confidentiality by its absence to anyone who knew the order existed,
and one that ranked differently would do it by its position. **No audit event**, matching the other palette
path: this fires on typing, and the disclosure worth recording happens when the order behind the link is
opened, where it is already audited.

### One deliberate deviation, stated rather than smuggled

**The medication survives the redaction.** A title of nothing but the placeholder would make every restricted
patient's order the same row and useless as a result for the term the searcher actually typed. The medication
text is not a patient identifier, and the row keeps its deep link so a caller who should have access can still
get there and be audited by the gated read at the other end. A test pins it, so it cannot be "tightened" into
uselessness by somebody reading only the redaction.

### The redaction sentence is now shared

It was a `private const` on the third provider. **HIS-176 exists precisely because one palette path made a
promise and the other did not**, so two copies of the sentence would be the next way for them to disagree; it
moved to `PharmacySearch.RedactedPatient` and a test asserts both paths use it.

### How many patient read paths exist, and whether all of them are covered

**Five. Four are covered; the fifth is already queued as HIS-177.**

| Path | Treatment |
|---|---|
| `GetPatientByIdQueryHandler` | refuses without the tier, and audits the refusal (HIS-149) |
| `SearchPatientsQueryHandler` | redacts identifiers and location, keeps the typed name, audits on disclosure (HIS-149) |
| `PatientMedicationProfileSearchProvider` | palette by patient — redacts (HIS-149) |
| `PharmacyOrderSearchProvider` | palette by medication — **redacts (this task)** |
| `GetPatientFhirQueryHandler` | **audited but NOT gated** — HIS-152 added the audit, HIS-149's refusal was never applied. **HIS-177.** |

**There is no sixth in this class:** only two `ISearchProvider` files exist in the codebase, and the inventory
one never reads a patient.

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Confidential|FullyQualifiedName~GlobalSearch"` — **Failed: 0, Passed: 30, Skipped: 0**
(24 before; six are new).

**Checked by mutation, as this project's guard discipline requires:** with the permission check forced to
`true` — the pre-HIS-176 behaviour — **two of the six new tests fail**, and they are the two that assert
redaction. The other four are invariants that held before as well and are correctly indifferent.

### Files

`Features/Search/PharmacySearchProviders.cs`,
`tests/.../Features/Emr/Patients/PatientConfidentialityAccessTests.cs` (+6 cases),
`tests/.../Features/Shared/GlobalSearchTests.cs` (one construction site). **No migration.**

## HIS-175 · An EMR alert type that no pharmacy rule governs is now named as such, and the guard fails from both ends · 2026-09-24

The last of the nine failures the owner's merge `84b825ff` brought in. The block expected a new
`CdsRuleKind`; **the measurement says otherwise** — the failing assertion was `Expected: 7, Actual: 6`, and it
was counting **EMR alert types**, not rule kinds.

### What `main` actually added

`ClinicalAlertType.HighAlertMedication` (commit `3484a302`, *"Close the clinical reference data gaps…"*).
`CdsRuleKind` still has its twelve members — the guard's *"eight kinds with no alert stream"* assertion passed
untouched. The EMR's prescribing preflight raises the new type from `MedicationDefinition.IsHighAlert`, and
**no pharmacy rule kind claims it.**

### Should it have an alert stream? No — and mapping it anywhere would have been a misattribution

**`HighAlertMedication` is deliberately left unmapped, in a sentence a reviewer can disagree with:** pharmacy's
catalogue has no high-alert rule kind, and the nearest candidates are about something else —
`Controlled` is narcotics custody, `LookAlike` is confusable names, `Monitoring` is required follow-up — so
attributing high-alert overrides to one of them would let the governance screen **propose demoting that rule
on evidence about insulin.**

**The right answer is a `CdsRuleKind.HighAlert` of its own**, which needs an enum member, a default severity in
the governed catalogue, i18n in both languages, the frontend's union and possibly stored rule rows. That is a
task, not a line, and it is out of this one's scope (*"any other CDS behaviour"*). **The guard is the wrong
place to fix it** — a guard that invented the mapping would make the gap invisible, which is the exact failure
mode it exists to prevent.

### The guard now fails from both ends, which is the actual fix

`CdsAlertTypeMap` already named the rule kinds with no alert stream, *"because 'not in the dictionary' and 'we
forgot' look identical to the next reader"*. **It named only one end of a join between two enums with no
foreign key**, so a rule kind nobody classified failed loudly and an **alert type nobody claimed** surfaced as
an arithmetic mismatch — `Expected: 7, Actual: 6` — rather than as a sentence naming it.

So there is now a symmetric `WithoutRuleKind` set with its reason, a `HasRuleKind` predicate, and a mirror
test: *every EMR alert type is either governed by a rule kind or named as governed by none*. The count
assertion splits the total across the two sets rather than being raised, **so the next alert type added still
fails here.**

### Files

`Features/Pharmacy/Cds/AlertFatigueFeature.cs` (the named set and the predicate),
`tests/.../Features/Pharmacy/AlertFatigueTests.cs` (the split count and the mirror test). **No migration.**

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~CdsAlertFatigue"` — **Failed: 0, Passed: 8, Skipped: 0** (was Failed: 1, Passed: 6). The
wider `AlertFatigue|CdsDemotion` set: **18 passed, 0 failed.**

**And all three guards the merge broke, together: `MigrationBaseline|PermissionCoverage|CdsAlertFatigue` —
31 passed, 0 failed, 0 skipped. The owner's nine merge-introduced failures are closed.**

## HIS-174 · The first-dose sweep declares how it is authorised, and the answer that would have looked right was an off switch · 2026-09-24

`SweepFirstDosesCommand` carried no authorisation marker of any kind, so `AuthorizationBehavior` let **every
authenticated user** execute it — and what it executes closes and escalates clinical records.
`PermissionCoverageTests.EveryApplicationRequest_DeclaresHowItIsAuthorized` was failing on exactly that one
type, one of the failures the owner's merge `84b825ff` brought in.

### The declaration chosen, and why the obvious one was wrong

**`ISystemDispatchedRequest`.** The sweep is sent from `FirstDoseSweepHostedService` inside a
`BackgroundService` scope, where there is **no `HttpContext`**: `CurrentUserService.IsAuthenticated` reads
`httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated ?? false`, and `AuthorizationBehavior`
returns `Auth.Unauthenticated` **before any permission is examined**.

So giving this command an `IRequirePermission` would have made it **fail on every tick**, turned the coverage
guard green, and stopped a clinical safety sweep with nothing anywhere reporting it. **The green guard is what
would have made it dangerous** — the failure mode is not "the sweep is refused", it is "the sweep is refused
and the test suite says the system is now more correct".

### The doc comment that made the choice non-obvious, answered rather than ignored

The command's own comment advertises it as *"idempotent, **callable on demand**, and testable without starting
a host"* — and "callable on demand" is precisely the property that makes an undeclared command reachable. The
comment now says what that phrase does and does not mean: **callable by a test or another server-side caller,
not by a request.** If a pharmacist should ever be able to force a sweep, the pattern is a second,
permission-gated command delegating to this one — as `RequestReservationExpirySweepCommand` does for
`ExpireStaleReservationsCommand`. **Adding an endpoint is a different decision, and this marker does not
authorise one.**

### Whether anything routes it today

**Nothing does.** The only non-test sender in the repository is `FirstDoseSweepHostedService:45`; there is no
controller action, and the guard itself named no other type. That is a fact about today and **not a durable
property** — it is why the marker matters: it is the thing that will refuse an endpoint added later without a
gated wrapper, rather than silently accepting one.

**No HTTP trigger was added.** The sweep runs every five minutes and is idempotent, so the most a
forced run saves anyone is a few minutes' wait — not enough to justify a new endpoint nobody asked for.

### Files

`Features/Pharmacy/Doses/FirstDoseFeature.cs` — one marker on the declaration, and the reasoning in the doc
comment beside it. **No migration, no test changes.**

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~PermissionCoverage"` — **Failed: 0, Passed: 2, Skipped: 0** (was Failed: 1). The 17
`FirstDose` tests also pass, because the marker changes what the guard sees and nothing about what the sweep
does.

## HIS-172 · The patient profile is six components instead of one 850-line page, and its stylesheet is back inside its budget · 2026-09-24

`patient-profile.page.scss` compiled to **6.83 kB** against a **4 kB warning / 8 kB error** budget. The page
had grown panel by panel until one more would have failed the build outright.

### What shipped

Six components out of the page, each with its own stylesheet, and the page keeps only its frame:

| Component | What it owns |
|---|---|
| `ProfileFlagsComponent` | the pinned allergy / alert / medication cards |
| `ProfileParametersComponent` | the dosing-parameters card |
| `ProfilePendingComponent` | orders still in the pipeline |
| `ProfileSupplyPanelsComponent` | outpatient refills, reconciliation reviews and take-home supply |
| `ProfileTimelineFiltersComponent` | the kind chips and the date range |
| `ProfileLoadErrorComponent` | the "could not read this profile" state |

**`patient-profile.page.scss`: 6.83 kB → under 4 kB.** The page's own file now holds the shell, the header,
the two-up grid, the panel card the remaining sections share, and four rules that belong to them.

### Split, not shaved — and one thing that looked like shaving and was not

HIS-127's follow-up named the honest fix and declined the other: *"split it into components, not … shave
comments."* That is what this is. **Shaving moves the number without changing the page and the next feature
re-crosses it**, which is exactly how 6.83 kB happened.

One change does look like shaving and is the opposite: the page's CSS block comments became SCSS `//`
comments. Those are compile-time only, so **every word stays in the source and none of it ships to a
browser** — the reader keeps the explanation and the budget stops paying for it. It bought 14 bytes, which is
also the honest measure of how little comments were the problem.

### Two decisions inside the split

**`alertSeverity` and `prioritySeverity` moved into `profile-tone.ts` rather than being copied.** A component
cannot call its parent's method, and two copies of a four-line `switch` are how two panels start disagreeing
about what "High" means on a clinical alert. Both mappers now have a spec, because both have a default branch
and a default that returned the reassuring tone would paint an unrecognised severity as safe.

**The three transition panels are one component, not three.** Refills, reconciliation and take-home supply are
the same list shape answering the same question at three moments, and a reader always sees them together;
three components would have meant three copies of one list stylesheet.

**And three list rules came back after being removed.** `profile__pending`, `-row` and `-med` were shared by
the pending panel *and* two others — removing them when the first caller left broke nothing visible in a test
and would have broken two panels in a browser. They left only once all three callers had.

### The measured state of the rest, and one number that matters more than this task

The acceptance asked for before/after on every over-budget stylesheet. The honest answer includes a caveat:
**the build's warning list is not stable between runs** — repeated builds report 22 or 24 lines and differ in
membership for files nothing touched — so a single build is a sample, not a census. What is certain:

- `patient-profile.page.scss` **6.83 kB → under budget**, absent from every post-change build.
- **`queue/queue-board.page.scss` is 7.97 kB against the 8 kB ERROR threshold — about thirty bytes from
  failing the build**, unchanged by this task and more urgent than the page this one fixed.
- `queue/order-review.page.scss` 5.97 kB, `handheld/scan-frame.component.scss` 5.43 kB, then about nineteen
  more between 4.0 and 4.7 kB.

### Files

New: `patient-profile/profile-tone.ts` and `profile-tone.spec.ts`, `profile-flags.component.ts`/`.scss`,
`profile-parameters.component.ts`/`.scss`, `profile-pending.component.ts`/`.scss`,
`profile-supply-panels.component.ts`/`.scss`, `profile-timeline-filters.component.ts`/`.scss`,
`profile-load-error.component.ts`/`.scss`. Changed: `patient-profile.page.ts` (850 → 596 lines) and
`patient-profile.page.scss`. **No backend change.**

### Verified

`npx nx run-many -t lint test build -p his-pharmacy` — lint **all files pass**, **37 suites / 194 tests
passed, 0 failed** (36 / 191 before), production build succeeded with **no budget warning for
`patient-profile.page.scss`**. The page's existing 251-line spec passes untouched.

## HIS-171 · A user now sees the sentence the server wrote · 2026-09-24

`errorInterceptor` normalised every failure into an `AppError` carrying `status`, `title`, `detail` — and
**no `message`**. Every page in the repository reports a failure as `error?.message || <its own fallback>`.
So the left side was **always undefined**, in **121 places across 45 files in `his-pharmacy` alone**, and
**no user has ever seen a sentence the server wrote.** The server has been sending good ones the whole time:
`GlobalExceptionHandler` answers a concurrency conflict with *"This record was changed by someone else since
you loaded it. Reload and try again."*

### One place, and which one

The Scope offered two: give `AppError` a `message`, or expose a mapper from `his-shared` and adopt it at
every call site. **`AppError` gains the field.** Three reasons: it is **one change instead of 121** in this app
and seven more sweeps after it; it is **additive**, so no app that ignores it can break; and it fixes every
caller that already reads `error?.message` — which is all of them, including the five sites in `his-emr` and
one in `his-shell` that were broken the same way.

**`message` is the response body's `detail` and nothing else.** Not `title`, which is the server's error
**code** (`ResultExtensions.Problem` puts `error.Code` there) and would show a pharmacist
`"Destruction.WrongStatus"`; not a composition, which would prefix every message with that code.

**And it is left undefined when the body carried no sentence**, which is the load-bearing detail: a generic
"an unexpected error occurred" from the interceptor would have silently replaced every page's own specific
text with a worse one, everywhere, and nothing would have failed.

### The 409 stays translated, and that is not an inconsistency

HIS-128 put the conflict sentence in `his-pharmacy` deliberately, because **the server's detail is English and
this app runs in Arabic too**. That reasoning still holds for the one sentence that is always the same. For
every other failure an informative English sentence beats a generic local one — a trade made deliberately
here, not overlooked. A general answer needs the server to localise, or an error-code-to-key map; that is a
task, not a line.

### The fourteen remaining sites, swept in one place

Fourteen call sites pass their own fallback to `writeErrorMessage(translate, error, fallback)`, so on a
non-409 they still showed their own text. The helper now prefers the server's sentence over the fallback —
**one line, fourteen sites, no call-site edits.** Where a page passes no fallback at all (the handheld
case-supply screen clears its banner) it now says something instead of nothing.

### The same defect, 100 times, in another app

`his-inventory` reads `error.error?.detail ?? <fallback>` in **100 places across 46 files** — the raw
`HttpErrorResponse` shape, which never reaches a page because the interceptor throws an `AppError` that has
no `.error` property. Those 100 fallbacks have never not fired. Adopting the shape chosen here is a
mechanical `error.error?.detail` → `error?.message` sweep; it is out of this task's scope and is recorded in
`.control/LOG.md`. **`his-pharmacy`'s own instance of that shape was already fixed by HIS-128** — the survey
flagged it only because the comment explaining the fix names the old expression.

### Files

New: `his-shared/src/lib/http/error.interceptor.spec.ts` (7 cases). Changed:
`his-shared/src/lib/http/app-error.model.ts`, `error.interceptor.ts`;
`his-pharmacy/src/app/shared/write-conflict.ts` and `write-conflict.spec.ts` (+6 cases). **No backend change.**

### Verified

`npx nx run-many -t lint test build -p his-pharmacy his-shared` — lint **all files pass** on both,
**his-shared 26 suites / 129 tests** and **his-pharmacy 36 suites / 191 tests, 0 failed**, both builds
succeeded. Because this changes a library eight apps share, `his-inventory`, `his-emr` and `his-shell` were
built too: **all three succeeded.**

## HIS-170 · The dose board gets its first-dose and missed lists, the shortage board gets its projection, and an escalation now has somewhere to land · 2026-09-24

Three endpoints had no page: `GET /pharmacy/doses/first-dose`, `GET /pharmacy/doses/missed` and
`GET /pharmacy/shortages/projection`. The first-dose escalation had nowhere to link to, so the sweep that
raises it was shouting into a room with no door.

### What shipped

**The dose board is three lists behind one header**, switchable, and an escalation notification can deep-link
straight to the one it is about with `?list=firstDose&id=<tracking id>` — the linked row is outlined so the
reader does not have to hunt for it. A link naming a list that does not exist lands on the reconciliation list
rather than on a blank page, and a manual switch drops the highlight, because the emphasis belongs to the link
that asked for it.

The first-dose list shows **which side the delay sits on** from the server's own flag: a pharmacist who cannot
tell whether to chase the ward or the bench chases neither. Its button carries the count of **unresolved**
breaches — a badge that counted history would never go down, which is how a badge gets ignored.

**The projection is a second table on the shortage board, and that was the decision the block asked for.** Not
a column: a declared shortage is a governance fact about a supplier, a projection is a reading of one store's
shelves against its own demand, and the two have different keys, lifetimes and readers. A column would have
implied the rows were about the same thing, and they would not have lined up anyway. It shows only once a
location is chosen, because the endpoint takes a non-nullable location id and there is no all-locations answer
— an empty grid there would read as "nothing at risk".

Two figures are kept honest: `daysUntilShortage` prints "no rate" rather than a large number standing in for
never, and the **"no rate to project from" count is stated separately** from the graded ones, because it means
unranked rather than safe.

### The limitation is in the empty state, where somebody reading "nothing missed" will see it

Nothing in this system schedules eMAR slots from a prescribed frequency, so the missed-dose list only finds
gaps for doses somebody scheduled by hand. The empty state says exactly that, in both languages: *"A quiet
list is not proof that every dose was given."* A board that implied completeness it does not have would be
worse than no board.

### A guard, and what it found immediately

HIS-167 shipped a button bound to `common.close` — a key that has never existed. `ngx-translate` renders a
missing key **as the key**, so the template compiled, lint passed, the build succeeded, and the
catalogue-parity check was happy because a key missing from both files is missing from neither.

`i18n-template-keys.spec.ts` now reads every whole-literal `'x.y' | translate` and `.instant('x.y')` out of
the app and requires it to exist. **It failed on first run with six bindings across four pages** — `common.edit`
(three times), `common.confirm`, `queue.dose` and `queue.received` — all pre-existing, all rendering their own
key to a user today. The five missing keys were added in both languages.

### Files

New: `doses/dose-board.spec.ts` (9 cases), `shortages/shortage-projection.spec.ts` (7 cases),
`shared/i18n-template-keys.spec.ts` (3 cases). Changed: `doses/doses.models.ts`, `doses.service.ts`,
`doses.page.ts`/`.scss`, `doses.spec.ts`; `shortages/shortage.models.ts`, `shortage.service.ts`,
`shortage-board.page.ts`/`.scss`, `shortage-board.page.spec.ts`; `public/i18n/en.json` and `ar.json`.
**No backend change.**

### Verified

`npx nx run-many -t lint test build -p his-pharmacy` — lint **all files pass**, **36 suites / 185 tests
passed, 0 failed**, production build succeeded. My SCSS addition pushed `shortage-board.page.scss` 133 bytes
over the 4 kB budget; it was trimmed under by reusing rules the file already had, rather than becoming the
22nd page on that warning list.

## HIS-169 · The analytics page shows the distribution, not only the mean, and the workload filters that existed can now be used · 2026-09-24

Two endpoints — `GET /pharmacy/analytics/turnaround/percentiles` and `…/turnaround/outpatient` — had no page,
and the workload query's `pharmacyLocationId` and `userId` filters had always been accepted by the backend and
never sent by the client. So the page showed one mean and one median, and the tail where a service failure
actually lives was measurable and unread.

### What shipped

Two sections on the existing analytics page, plus the two filters:

- **Turnaround distribution** — p50, p90 and p99 beside the mean for each step, with the **volume measured in
  its own column**, and a pharmacist filter that narrows only this figure.
- **Outpatient journey** — received, filled, collected, as its own section rather than extra columns on the
  order report, because the wait at the counter is a step no order-level figure measures at all.
- **Workload** — a location select and a staff picker, the two filters the endpoint already took.

### Every label states its anchor, because one of them measures less than its obvious title

The block asked for one fact from HIS-122's LOG to be carried into the UI rather than lost:
`OutpatientPrescription` records `ValidFrom` as a **date** and keeps **no prescribed-at instant**, so a
minutes-level *"written → filled"* is **not measurable from what exists**. The journey is anchored on the
pharmacy order's `ReceivedAt`, which is a real business instant and the earliest honest anchor.

So the step labels are "Received at pharmacy → filled", "Filled → collected at the counter" and "Received at
pharmacy → collected" — never "written to filled" — and the section carries a line saying why in both
languages. **A chart that silently means something narrower than its title is the same defect class as a
comment nothing enforces.**

### Two smaller decisions

**A step with nothing measured shows an em dash, never a zero.** No measurement is not a fast one, and a
nought in a p99 column would read as the best possible service rather than as the absence of evidence.

**The pharmacist filter re-reads only the distribution.** Re-running the page's other eight requests to change
one table would be eight wasted round trips; a test asserts it does not.

### A correction to what HIS-167 and HIS-168 recorded

Both entries said "nine" SCSS files exceed the 4 kB budget. **The real figure is 21** — I read it from a
`tail`-truncated build log. The claim that none of the three stylesheets added by those tasks is among them
still holds and was re-checked here. `analytics.page.scss` **is** in the list and this task did not touch it.

### Files

New: `analytics/analytics.spec.ts` (8 cases). Changed: `analytics/analytics.models.ts` (the step, percentile
and outpatient types plus the anchor-naming label map), `analytics/analytics.service.ts` (both endpoints, and
the two workload filters), `analytics/analytics.page.ts`, `public/i18n/en.json` and `ar.json`. **No backend
change.**

### Verified

`npx nx run-many -t lint test build -p his-pharmacy` — lint **all files pass**, **33 suites / 166 tests
passed, 0 failed**, production build succeeded. Every i18n key the new markup uses was checked to exist in
**both** en.json and ar.json, because `ngx-translate` renders a missing key as the key and neither lint nor
build notices.

## HIS-168 · Alert fatigue gets its screen: which alerts are being overridden, and the proposals to quieten them · 2026-09-24

Four endpoints — `GET /pharmacy/cds/alert-fatigue`, `GET|POST /pharmacy/cds/demotions`,
`POST /pharmacy/cds/demotions/{id}/decide` — existed with no page. The evidence that a safety alert is being
overridden 95 % of the time was measurable and unreadable.

### What shipped

One page, `/cds/alert-fatigue`, carrying all four routes, because they are one argument: **the rollup** says
which alerts pharmacists are overriding, **a proposal** says what should be done about one, and **a decision**
settles it. Split across screens, the evidence would be read in one place and acted on in another — which is
how a governance record ends up with proposals nobody can trace to numbers.

### A kind with no data is not a kind with an override rate of zero

The backend distinguishes them (`hasData: false`, `overrideRate: null`, and it refuses to propose a demotion
for such a kind). The page prints "no data" rather than a nought, and says how many kinds are in each group
without ever summing them. **Collapsing the two would make every unused rule a demotion candidate** — a rule
nobody has triggered is not a rule nobody minds.

The "how this reads" column shows **the server's own explanation string**, not a re-derivation. A second
opinion computed in the client could disagree with the numbers printed beside it.

### Maker-checker: surfaced, because the backend records it but does not enforce it

The block asked for the proposer to be visible at the moment of deciding, and said to report it rather than
invent a distinction the backend does not make. What is actually there:

- **The record distinguishes them.** `CdsDemotionProposal` carries `proposedByUserId`/`proposedByName` and
  `decidedByUserId`/`decidedByName`, and notes are required for both answers.
- **The rule does not.** `CdsDemotionProposal.Decide` checks only that the proposal is open, that a decider
  is named, and that notes were given. **It does not refuse a self-decision** — unlike journal entries, where
  HIS-157 made exactly that refusal explicit.

So the page names the proposer in the decision dialog and **warns** when the two are the same person, and the
decision still goes through. Blocking it in the client would be a rule this page invented, invisible to every
other caller of the same endpoint.

### Two smaller decisions

**A proposal sends no evidence.** The server re-measures it, because a proposal whose numbers came from a form
is a proposal whose numbers can be typed. A test asserts the request body carries no counts.

**The form opens on an option that is genuinely quieter** than what is in force, and mirrors the aggregate's
own `IsQuieter` rule so a proposal that cannot succeed is not offered. The server still decides.

### Files

New: `cds/alert-fatigue.page.ts`/`.scss`, `cds/alert-fatigue.spec.ts` (13 cases). Changed:
`cds/cds.models.ts` (the fatigue and proposal types, `isQuieter`), `cds/cds.service.ts` (the four routes),
`app.routes.ts`, `shared/pharmacy-nav.component.ts`, `public/i18n/en.json` and `ar.json` — which also gain
the `destruction.close` label HIS-167's dialog referenced as a key that did not exist. **No backend change.**

### Verified

`npx nx run-many -t lint test build -p his-pharmacy` — lint **all files pass**, **32 suites / 158 tests
passed, 0 failed**, production build succeeded. The new stylesheet went **43 bytes over** the 4 kB budget on
first build and was trimmed under it rather than added to the nine pages already warning; **none of the three
stylesheets added by HIS-167 and HIS-168 appears in that list.**

## HIS-167 · A pharmacist can now run a controlled-waste destruction end to end from the app · 2026-09-24

Seven endpoints under `/pharmacy/destruction` existed, were tested, and **had no page at all** — a search of
the whole `frontend/` tree for the route returned zero hits across all six Angular apps. The register, the
waste report, and every step of the spine were reachable only from a REST client.

### What shipped

Two pages in `his-pharmacy`, both bilingual:

- **`/destruction`** — the register, plus one dialog per batch carrying whichever of the four actions it is
  currently owed: add lines, authorise (naming a witness), destroy, file the certificate.
- **`/destruction/waste-report`** — what was destroyed over a period and why.

**All seven routes are consumed.** `GET /` (register), `GET /waste-report`, `POST /` (open),
`POST /{id}/lines`, `POST /{id}/authorise`, `POST /{id}/destroy`, `POST /{id}/certificate`.

### The register is built around what each batch is waiting for, not around its status

Those are not the same thing, and the difference is the point: **a destroyed batch still owes its
certificate.** The stock has left the ledger, nothing else will happen to it, and the document a regulator
asks for is the one most easily forgotten once the shelf is clear. `destructionNextStep` derives that, the
register shows it in its own column, and the case has its own test.

### Two decisions about where rules live

**The witness rule is not re-implemented in the client.** Whether a witness is required is policy, and the
server also refuses an authoriser who names themselves. The page collects the name, sends it, and shows the
refusal. A client-side "witness required" would be a second copy of a rule it cannot see, and wrong for every
batch the policy exempts.

**Every action shows the server's own message unchanged.** These endpoints refuse for reasons a client cannot
predict — a controlled medication in a waste batch, a line appended to a batch somebody else has authorised —
and rewording any of them would let the page's explanation drift from the rule that produced it.

### The waste report is its own page, and its two totals are never added together

Controlled and non-controlled destruction are counted separately by the backend on purpose: they happen under
different rules and are reported to different people, so one total would be useless to both. The page shows
them side by side, the controlled card is visually set apart, and the header says why. A test asserts the
waste total equals the sum of its own reason rows and **not** the sum including the controlled figures.

### One thing that cannot be finished from the frontend

The certificate is filed **by identifier**, not by uploading a file, and the page says so. The endpoint
requires an attachment classified `WasteDestructionCertificate` — which exists, and HIS-124 deliberately
separated it from the controlled `DestructionCertificate` so that filing a certificate for four boxes of
expired paracetamol does not need controlled-drug rights. But `PharmacyAttachmentOwner` has **no
waste-destruction member**: its nine values include `ControlledDestruction`, which is the controlled chain.
So the document cannot be stored against a waste batch without adding one enum member, and backend is out of
scope for this task. Uploading it under `ControlledDestruction` would have recorded a controlled-chain owner
for ordinary waste and undone exactly the separation HIS-124 built.

### Files

New: `destruction/destruction.models.ts`, `destruction.service.ts`, `destruction.page.ts`/`.scss`,
`waste-report.page.ts`/`.scss`, `destruction.spec.ts` (14 cases). Changed: `app.routes.ts` (two routes),
`shared/pharmacy-nav.component.ts` (two entries), `public/i18n/en.json` and `ar.json`. **No backend change.**

### Verified

`npx nx run-many -t lint test build -p his-pharmacy` — lint **all files pass**, **31 suites / 145 tests
passed, 0 failed**, production build succeeded. The four SCSS budget warnings are pre-existing and on other
pages; neither new stylesheet is among them.

## HIS-166 · A pharmacy device endpoint must be a URL this server can call, and one it cannot is refused politely · 2026-09-24

The only validation on a device endpoint anywhere in the application was `MaximumLength(500)` — no scheme, no
absolute-URI check. The HTTP adapter's own guard was `Uri.TryCreate(..., UriKind.Absolute, ...)`, which is
scheme-**agnostic**. So `file://`, `ftp://` and `ws://` passed both gates, and `HttpClient.SendAsync` raises
`NotSupportedException` on all three — **an exception out of a method whose entire contract is to return
`Rejected`**, triggered by a device somebody saved months earlier.

### Two defects, both fixed

**The scheme is now pinned to http/https in the validator and in the adapter's guard.** The rule lives in one
place, `PharmacyDeviceEndpoint`, so the save path and the dispatch path cannot disagree about what is
dispatchable; the adapter still applies it at dispatch time rather than trusting a validator ran, because an
endpoint can arrive from a row saved before this existed, a restore, or a direct database edit. The catch also
takes `NotSupportedException` and `UriFormatException` as belt-and-braces: if one ever gets past the guard,
the contract that this method does not throw matters more than being right about which guard missed.

**The rejection no longer carries network detail.** `Rejected(ex.Message)` returned
`HttpRequestException`'s text verbatim — resolved host, port and socket error, i.e. internal network topology,
written onto the command row and shown to whoever asked for a label. The rejection now names the correlation
key and the detail goes to the log: **the engineer reading the log gets the message, the caller gets the key
that finds it.**

### Hosts are deliberately NOT restricted, and this is where HIS differs from its siblings

A sibling project refuses internal hosts because its webhook targets belong to customers, so a private address
there is server-side request forgery. **Here the targets are dispensing cabinets, label printers and carousels,
which live on the hospital's internal network by definition** — a private-range deny-list would refuse the
primary use case and permit only the exotic one. So the shape chosen is an **allow-list by default, and the
allow-list is the device registry itself**: a device row exists only because somebody holding
`pharmacy:devices:govern` created it. This type's job is to check that what they typed is a URL this server can
use, not to second-guess where their hardware is. Tests pin `10.4.2.17` and `localhost:9100` as **valid**.

### One thing added beyond the two defects

Credentials in the URL are refused. This endpoint is written into command rows and log lines by design, so
`http://pharmacy:hunter2@cabinet-3/…` would put a password in exactly the log line this task adds — the fix
for leaking detail into a rejection, undone by the endpoint itself.

### Files

`Features/Pharmacy/Devices/PharmacyDeviceEndpoint.cs` (new),
`Features/Pharmacy/Devices/PharmacyDeviceFeature.cs`,
`Infrastructure/Services/HttpPharmacyDeviceAdapter.cs`,
`tests/.../Features/Pharmacy/PharmacyDeviceEndpointTests.cs` (new, 20 cases). **No migration.**

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~PharmacyDevice"` — **Failed: 0, Passed: 34, Skipped: 0** (14 before). The 14 existing
device tests pass unchanged, including the one that registers a device with no endpoint at all: a simulator
has none, and the adapter says so at dispatch time rather than the registry refusing to record the device.

## HIS-165 · The three background sweeps that could die silently now report a heartbeat, and `/health/ready` says so · 2026-09-24

The risk was already written here in this codebase's own words. `OutboxHealthCheck`'s doc comment: health
checks covered only DB and Redis, with no visibility into the outbox backlog — *"the dispatcher hosted service
that drains it could die silently and nothing would notice"*. **Three sweeps were left out of that fix**:
`ReservationExpiryHostedService`, `FirstDoseSweepHostedService` and `StockExpiryHostedService` had no
heartbeat and no registered check.

**The symptom of one dying is not an error — it is a slow absence of work.** Expired reservations hold stock
nobody can use and nobody comes back for. Expiry events stop being raised, and expiry was already the thing
somebody had to remember to look at. And worst: a first dose that is verified, dispensed and then simply never
given **raises no event at all**, which is why that sweep exists — so a dead sweep looks exactly like a ward
where every first dose was given on time.

### What shipped

All three record a heartbeat on each successful pass, and each has a check registered on `/health/ready`,
where the deploy already looks. A check goes **Degraded** past 2 missed passes and **Unhealthy** past 6, and
the response carries the interval, the missed-pass count and the last-success timestamp — because "Degraded"
on its own starts an investigation rather than ending one.

Each sweep's interval now lives **on its health check**, and the poller times itself by that constant, so a
check cannot end up judging a sweep against a cadence the sweep no longer keeps.

### The thresholds are multiples of each sweep's own interval, not one figure

A bare "older than one interval" would flap on every pass: a heartbeat is by definition up to one interval
old, plus however long the work took. And the three cadences differ by a factor of twelve — five minutes
against an hour — so one shared number would have made the hourly sweep permanently unhealthy, and the usual
response to a check that is always red is to stop looking at it. The existing pair already implies the
multiple: a flat three minutes against a thirty-second poll is **six** intervals, which is exactly the
multiple used here for Unhealthy. Nothing new is treated as broken; the Degraded tier is an earlier warning
the existing pair does not have.

### A guard, because the finding was an omission rather than a mistake

Three of six sweeps were fixed and three were not, and nothing said so. A seventh added next month would
repeat the finding exactly — so `BackgroundSweepVisibilityTests` reflects over every `BackgroundService` in
the API assembly and requires each to declare how its failure becomes visible: a heartbeat and check, the
outbox's backlog check (a **stronger** signal than a heartbeat, since a dispatcher that ticks without draining
is also broken), or an explicit reason it needs neither — `ReferenceDataBootstrapper` runs once at startup
and exits on purpose, so "it has not ticked recently" is its correct state.

### Two mechanisms, stated because a later reader will find one and assume it is the only one

Scheduled work in this process runs on **two** mechanisms: these `BackgroundService` pollers, and **Hangfire**
recurring jobs registered in `Program.cs` — eleven of them, with their own dashboard at `/hangfire`, their own
storage and their own retry behaviour. This work covers the first only. That fact is now recorded on
`IWorkflowHeartbeat` and in the guard's own doc comment, which is where somebody looking at one will be.

### Files

`Common/HealthChecks/SweepHeartbeatHealthCheck.cs` (new), `Common/HealthChecks/SweepHeartbeats.cs` (new, the
three checks), `Common/HealthChecks/IWorkflowHeartbeat.cs` (its doc said "these two"; five pollers use it now),
`Services/{ReservationExpiry,FirstDoseSweep,StockExpiry}HostedService.cs`, `Program.cs`,
`tests/.../Common/HealthChecks/SweepHeartbeatHealthCheckTests.cs` (new, 21 cases),
`tests/GreenLand.API.Tests/Middleware/BackgroundSweepVisibilityTests.cs` (new, 2 guards). **No migration.**

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~HealthCheck|FullyQualifiedName~HostedService"` — **Failed: 0, Passed: 33, Skipped: 0**
(12 before). Also the whole API suite, since the guard lives there: **Failed: 0, Passed: 38, Skipped: 0.**

## HIS-164 · A cache entry this deployment cannot read is now a miss, not an outage that lasts until the TTL · 2026-09-24

`CacheService.GetAsync<T>` was `return bytes is null ? default : JsonSerializer.Deserialize<T>(bytes);` —
unguarded. A cache entry and the type that reads it are **versioned separately**: the bytes were written by
whatever was deployed when they were written, and are read by what is deployed now. So changing a cached
DTO's shape — a renamed property, a tightened type, a nullable dropped — made **every read of a stale entry
throw**, on a path whose entire purpose is to be faster than the source it caches. The endpoint stayed down
**until the TTL ran out**, which no amount of redeploying shortens.

### What shipped

An unreadable entry is now a **miss**: the value this process asked for is not in the cache, which is the
honest answer. The caller then does what it does on any miss — reads the source and writes the entry back in
the new shape — so the key repairs itself as a side effect of being used. The bad entry is also evicted, for
callers that read a key they never write.

The warning names the key **and the type that could not read it**, because "deserialization failed" sends
somebody reading every cached DTO in the system. It is logged **once per key**: a deployment that changes a
shared DTO invalidates every entry derived from it at once, and logging per read would bury the one line that
matters under thousands of copies of itself, exactly when somebody is reading the logs to find out what broke.

Two details that are easy to get wrong and are commented in place:

- **The dedupe set is static**, because the service is registered `Scoped` — an instance field would dedupe
  nothing. It is also **capped**, because an unbounded set keyed by cache keys would be a memory leak
  introduced by the fix for a deployment problem.
- **A failed eviction is swallowed and logged**, not rethrown. The recovery path must not be able to fail the
  request it is recovering; rethrowing there would reintroduce the defect one line lower. A test asserts it.

`FakeCacheService` was given the same behaviour — a double that threw where production returns null hands
tests the wrong answer about production.

### Why the guard alone, and not a versioned cache key

A version prefix on every key (`v7:kpi:dashboard`) makes stale entries **unreachable** rather than caught,
which is the stronger fix for this one failure mode — and it is **not a substitute**, for two reasons. It
cannot help a truncated write or a value edited into Redis by hand, and it turns every deployment into a
**cold cache for the whole application**: a guaranteed stampede against the source on every release, traded
for a fault that previously affected only the keys whose shape actually changed. The guard degrades exactly
the affected keys and nothing else. A versioned key is worth doing **as well**, deliberately and with the
stampede accounted for; it is recorded as a follow-up rather than smuggled in here.

### Files

`Infrastructure/Services/CacheService.cs`, `tests/.../TestDoubles/FakeCacheService.cs`,
`tests/.../Common/CacheServiceTests.cs` (new, 10 tests). **No migration.**

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test tests/GreenLand.Application.Tests -c Release --no-build --filter "FullyQualifiedName~Cache"` —
**Failed: 0, Passed: 12, Skipped: 0** (2 before). Widened to the double's consumers
(`…|Login|Mfa`): **Failed: 0, Passed: 28, Skipped: 0.**

## HIS-163 · A business rule this system cannot read can no longer be saved, and one already stored now says so · 2026-09-24

`BusinessRuleDefinition.ConditionJson` is typed by an administrator. The evaluator treats a condition it
cannot read as "did not match" — which is **correct**, because one bad edit must not crash a running workflow
or fire a rule nobody configured. What was wrong is that the save path checked only `NotEmpty()`, so **the
writer accepted what the reader could not use**, and the reader said so nowhere. The rule then sits in the
list, active and in date, and does nothing: **a safety rule switched off by a typo, logged nowhere.**

### What shipped

The reader now answers two more questions, from the same parser, so a second opinion cannot drift from it:

- **`RuleConditionEvaluator.TryValidate`** — asked by the create *and* update validators before a rule is
  stored, with a message naming what is wrong and where (`condition.conditions[1]: …`).
- **a `problem` out-parameter on `Evaluate`** — so the evaluation service can report a row that predates
  the gate, came from a restore, or was edited straight in the database, naming the rule's id and name.

**`BusinessRuleActionsParser`** does the same for the actions payload, replacing a `JsonSerializer` call in
the service and a `NotEmpty()` in each validator with one shared reader.

### The checks go well past well-formedness, because that is not the interesting failure

`{"Field":"Job.Code","Operator":"equals","Value":"RN"}` is valid JSON, deserializes without complaint, and
**can never match anything** — the evaluator's `switch` is over string literals, so `"equals"` is not
`"Equals"` and falls through to `default: return false` for ever. No JSON check would have caught it. Also
refused: an unknown group operator (silently evaluated as **AND**, which is not what it says), a missing
field, operator or value, `In` without an array, `Contains` without a string — and **an empty `AND` group**,
which is vacuously *true*, so a rule carrying one fires for **every** subject rather than none. That last one
is the more dangerous direction and it was reachable too.

### The deliberate limit

`Evaluate` still returns exactly what it always returned, including for a condition it now reports a problem
with. A logging change may not quietly alter what an existing stored rule decides — turning one off, or on.
The boundary refuses new bad conditions; this only makes the old ones audible. A test asserts that limit so
it cannot be widened by accident.

### Stored-JSON sites: 2 changed, 7 deliberately left

Nine `catch (JsonException)` sites exist in `src`. Changed: the two admin-typed ones above. Left, with
reasons: `PublishClinicalNoteTemplateVersionCommandValidator` and `WorkflowGraphParser` **already** validate
at the boundary and report (the pattern this copies); the three OpenAI extraction handlers return a visible
`OpenAi.InvalidResponse` failure rather than a silent fallback; `WorkflowEngine.ReadContext` and
`CredentialRateLimiting` read application-written JSON that round-trips. **Only human-written text is
reachable by definition**, which is what separates the two changed sites from the seven.

### Files

`Common/Services/RuleConditionEvaluator.cs`,
`Features/Hr/BusinessRules/BusinessRuleActionsParser.cs` (new),
`Features/Hr/BusinessRules/BusinessRuleJsonRules.cs` (new),
`Features/Hr/BusinessRules/BusinessRuleEvaluationService.cs`,
`Commands/CreateBusinessRuleDefinition/CreateBusinessRuleDefinitionCommandValidator.cs`,
`Commands/UpdateBusinessRuleDefinition/UpdateBusinessRuleDefinitionCommandValidator.cs`,
`tests/.../Features/Hr/BusinessRules/BusinessRuleJsonValidationTests.cs` (new, 13 tests). **No migration.**

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~BusinessRule|FullyQualifiedName~RuleCondition"` — **Failed: 0, Passed: 33, Skipped: 0**
(20 before). Widened to the rule engine's consumers
(`…|Roster|ShiftSwap|Credential`): **Failed: 0, Passed: 86, Skipped: 0.**

## HIS-162 · Multi-item stock writes now take their locks in one fixed order, so two users doing the same thing in a different sequence cannot deadlock · 2026-09-24

A handler that takes one advisory lock cannot deadlock with itself. A handler that takes **several in a
loop** can: two operations each holding the other's next lock wait forever. The defence is not more
locking, it is **one deterministic sequence** — if every caller asks for the same pairs in the same order,
one of them simply waits and then proceeds.

`CreateWarehouseTransferCommandHandler` and `VoidWarehouseTransferCommandHandler` each wrote that
protocol out by hand and were right. `CreateGoodsReceiptCommandHandler` acquired one lock per line as its
index loop reached it — and that loop walks `request.Lines` **in the order the client submitted them**. So
**two people receiving the same purchase order with its lines listed in different sequences could deadlock
each other**, with no load required. `VoidGoodsReceiptCommandHandler` had the same defect for a different
reason (below).

### What shipped

A single implementation of the protocol, `ConcurrencyLockOrdering.AcquireAllAsync`, which collapses
duplicates and sorts by warehouse then item — the transfer handlers' existing choice, kept rather than
improved on, because what matters is only that every caller agrees. **All four handlers now call it**,
including the two that were already correct, so there is one copy of the rule instead of four promises to
remember it.

### The two things the tests found

**The void path's loop order is not a client order — it is an unspecified database order.** Its
`Include(g => g.Lines)` carries no `OrderBy`, so the sequence is whatever the provider returns; lines
submitted 3rd, 2nd, 1st came back 3rd, 1st, 2nd. That is **worse** than a client order, not better: a
client order can at least be reasoned about, while an unordered read can change with the provider, the EF
version or the query plan, and nothing in the code says it may not. The test was rewritten to assert the
sequence is the fixed one however the read hands it over.

**Nine multi-lock sites still do not sort.** Measured this cycle: **16 sites that take more than one lock,
across 13 files — 5 sorted before this task, 7 after.** The remaining nine are named in `.control/LOG.md`.
This task's scope was the two handlers the audit named; the convention is not yet universal.

### Files

`Features/Inventory/Common/ConcurrencyLockOrdering.cs` (new),
`GoodsReceipts/Commands/CreateGoodsReceipt/CreateGoodsReceiptCommandHandler.cs`,
`GoodsReceipts/Commands/VoidGoodsReceipt/VoidGoodsReceiptCommandHandler.cs`,
`WarehouseTransfers/Commands/CreateWarehouseTransfer/CreateWarehouseTransferCommandHandler.cs`,
`WarehouseTransfers/Commands/VoidWarehouseTransfer/VoidWarehouseTransferCommandHandler.cs`,
`tests/.../Features/Inventory/ConcurrencyLockOrderingTests.cs` (new, 5 tests). **No migration.**

### Verified

`dotnet build GreenLand.slnx -c Release` (0 errors), then
`dotnet test tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Lock|FullyQualifiedName~GoodsReceipt|FullyQualifiedName~WarehouseTransfer"` —
**Failed: 0, Passed: 124, Skipped: 0.** Checked by **mutation**, as the inventory plan requires for
anything concurrent: with the sort removed from the shared helper, **3 of the 5 new tests fail**; with it
restored, all pass.

## HIS-161 · The refill counter is now locked on the prescription, not on the drug · 2026-09-23

**Everything about the counter was already right.** `FillsUsed` is a field on the aggregate with a
private setter, `FillsAllowed => RefillsAllowed + 1`, `FillsRemaining` clamped at zero, and
`RecordFill` throws when exhausted. What was wrong was **the key of the lock taken around it**:
item and warehouse.

That key is wrong in **both** directions. It **fails to serialise** two fills of the *same* prescription
— they take the same pair lock and neither is held against the other's counter — and it **needlessly
serialises** two fills of *different* prescriptions that happen to share a drug and a warehouse. The key
was the item; the thing being counted is the prescription.

### What shipped

`IInventoryConcurrencyLock` gains `AcquireAsync(Guid recordId)`, and the dispense handler takes it on the
prescription inside the transaction that commits the fill.

**The two keys cannot collide.** PostgreSQL's advisory locks have two **separate** key spaces — the
single-`bigint` form and the two-`int` form do not overlap — so a record lock is never accidentally the
same lock as an item/warehouse lock, whatever the hashes happen to be. **This task adds a key; it does
not replace one.**

The Guid→`bigint` fold is written out rather than using `GetHashCode()`, because the key must mean the
same thing in every process that takes it: two API instances filling one prescription have to contend.
`Guid.GetHashCode()` happens to be deterministic today, but nothing promises that, and **a key that
silently stops matching is a lock that silently stops locking.**

**The re-read is inside the lock, deliberately.** The refill gate reads with `AsNoTracking`, so the
handler's read is the first tracking read of the row and therefore sees committed truth rather than what
the gate saw moments earlier. Reading it before taking the lock would have produced a gate that enforces
nothing — HIS-154's failure mode exactly.

**And the aggregate's refusal is now reachable as a refusal.** `RecordFill` throws; until this task that
throw could only be reached by a caller who had already passed the gate, so it would have surfaced as an
unhandled exception. A second filler who loses the race is now
`OutpatientPrescription.NoFillsRemaining`.

### Three things the tests found, all worth knowing

1. **Two sequential fills are refused by the §13 refill gate, not by the new lock** —
   `Dispense.RefillNoFillsRemaining`, before the handler reaches the counter. The test asserts that and
   says so: a caller arriving *after* another has finished is the gate's case; the lock is for the pair
   that both pass the gate and then contend, which two sequential calls over one connection cannot
   reproduce. So the task's own assertion is that **the handler takes a lock keyed on the prescription**,
   proved with a recording lock double.
2. **The item/warehouse lock is taken by `InventoryStockGateway`, not by the handler** — a recorder
   handed to the handler never sees it. That is the cleanest evidence that the two locks are taken by two
   different collaborators for two different things, and the test asserts the empty collection rather
   than pretending otherwise.
3. **Two prescriptions for the same drug and one patient cannot both be filled** — the §13
   duplicate-therapy gate refuses the second, a clinical rule with nothing to do with locking. So that
   half is asserted through the **keys**: the first fill's lock is keyed on its own prescription and not
   on the second, which is exactly the property that means neither waits on the other.

**Files.** `Common/Interfaces/IInventoryConcurrencyLock.cs`;
`Persistence/InventoryConcurrencyLock.cs`;
`Features/Pharmacy/Dispensing/DispenseFeature.cs`;
`tests/.../TestDoubles/NoOpInventoryConcurrencyLock.cs`;
`tests/.../Pharmacy/OutpatientPrescriptionTests.cs` (three new tests) and **fourteen** handler
construction sites across the pharmacy test suite. No migration.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Refill|FullyQualifiedName~Prescription"` — **Failed: 0, Passed: 14, Skipped: 0**
(11 before).

## HIS-160 · A corrected administration is now followed by a link, not inferred from a slot · 2026-09-23

`LaboratoryResult` has carried `CorrectsResultId` and a `CreateCorrection` factory all along.
**`MedicationAdministration` had twelve public properties and no `Corrects*` field of any kind.** So the
lab correction was followed and the eMAR correction was **inferred** — from the pair
`(MedicationOrderId, ScheduledAt)`, which nothing in the schema enforces as unique.

That inference is load-bearing for a clinical figure (doses given on a medication profile), and
HIS-127's own LOG told the next feature to copy the rule — so **every copy inherited the documented
trade**: two genuinely separate doses booked on one order at the identical instant collapse into one.

### What shipped

`MedicationAdministration.CorrectsAdministrationId` plus a `CreateCorrection` factory mirroring the lab
one, and `AdministrationCorrections.Collapse` now **prefers the link and falls back to the slot**.

The factory returns a new row in `Scheduled` status carrying the same order, medication and slot, so
the caller records its outcome through the ordinary `RecordGiven` / `RecordNotGiven` path — one way of
recording an outcome rather than a second, weaker one. It refuses to correct a row that has no outcome
yet, because there is nothing to correct.

**The grouping walks the chain to its root**, so a correction of a correction resolves to one event, with
a visited set because a cycle would otherwise hang the medication profile and nothing in the schema
prevents one.

### What the link buys, stated as a case

Two doses on one order, 08:00 and 09:00. The 08:00 one is corrected, and the correction moves its
scheduled time to 09:00 — **which is routine, because a correction is usually raised precisely to fix the
time.** The corrected dose and the genuine 09:00 dose now occupy the same slot on the same order.

**The slot inference reads those as one administration and counts one dose where two were given.** The
link keeps them apart. That is the case the inference could never get right, and it is now a test.

### What deliberately did not change

- **Two unlinked rows in one slot still collapse**, and a test asserts it — that is the documented trade
  for every row written before this column existed, and over-counting doses remains the dangerous
  direction of the two errors.
- **The ordering rule is untouched**: latest by audit `CreatedAt`, **not** by `AdministeredAt`, because a
  correction very often back-dates the administration time. A test now re-asserts that with a
  back-dated linked correction, so a future change to the ordering has to break it deliberately.
- A chain whose **root** carries no link is still identified by that root's slot. The limit of the fix is
  asserted rather than hidden: the link separates what actually carries one.

**Files.** `Domain/Entities/Emr/MedicationAdministration.cs`;
`Features/Pharmacy/PatientProfile/MedicationProfileCompletenessFeature.cs`;
`Migrations/20260923220233_MedicationAdministrationCorrectionLink`;
`tests/.../Pharmacy/MedicationProfileCompletenessTests.cs` (six new tests).

**Migration.** One nullable `uuid` column. **Folder before: 5 files, 195,321 lines (32.6 %). After:
7 files, 247,281 (41.2 %)** — headroom **352,719**, about six or seven migrations, clear of both the
500,000 squash trigger and the 600,000 cap. Measured in this task; the block's *"347,946 lines, 58 %"*
predates HIS-173's squash by three tasks.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~MedicationProfile|FullyQualifiedName~Administration"` — **Failed: 0, Passed: 32,
Skipped: 0** (26 before).

## HIS-159 · A line appended to a record somebody else has closed is now refused · 2026-09-23

HIS-128 ran twelve pharmacy commands through their real handlers against a deliberately interleaved
second writer. **Ten were refused.** `IssueToCase` and `AddDestructionLine` were refused by neither the
concurrency token nor the aggregate's state machine, and the reason was structural: **inserting a child
does not make EF write the parent**, so the parent's `RowVersion` never rotates and there is nothing to
compare. The aggregate's own status check then runs against **the state that writer loaded**, not the
state on disk.

So a writer holding an open case-supply record could append a line to one somebody else had already
closed, and the same for a controlled-drug destruction batch — a line landing on a record that was
finished.

### The fix is a conditional touch, not a token rotation — and that distinction is the whole design

Rotating the parent's token on every child insert would have closed this **and broken something that is
currently right**: two theatre runners issuing two different products to one case are **two legitimate
lines, not a lost edit**, and they must both succeed. A rotated token refuses the second one.

So each handler now issues **one `UPDATE` against the parent predicated on the state that makes the
append legal** — `Open` for a case supply, `Draft` for a destruction batch — inside the same transaction
as the child insert:

```csharp
var stillOpen = await dbContext.CaseSupplies
    .Where(s => s.Id == request.CaseSupplyId && s.Status == CaseSupplyStatus.Open)
    .ExecuteUpdateAsync(s => s.SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), token);

if (stillOpen == 0) return Conflict("…was closed by someone else while this line was being added.");
```

**Two appenders both match the predicate and both succeed; an appender whose parent has moved on matches
nothing and is refused.** It is the difference between *"has anyone touched this row"* and *"is this row
still something I may append to"* — and only the second is the question being asked. This is the
Scope's "set an explicit `UpdatedAt`" option rather than its "mark the parent modified" one, chosen
precisely because the latter cannot satisfy both halves of the acceptance.

### The pinning test was updated, not deleted

HIS-128 left `AddingAChildRow_DoesNotRotateTheParentsToken_SoTwoCollectorsBothSucceed` so that changing
this behaviour would be a deliberate act with a failing test attached. It is now
`TwoRunnersAddingDifferentLines_BothSucceed_BecauseThoseAreNotALostEdit` — **same assertions, unchanged,
because that behaviour was and remains correct**; only the name and the explanation changed, since the
old name advertised a conclusion that is no longer true. A new test,
`AppendingALine_ToAParentSomebodyElseHasClosed_IsRefused`, covers the shape that was uncovered.

**That new test was proved in both directions.** With the status predicate temporarily neutered to
`s.Status == s.Status`, it fails with its own assertion message — *"the line landed on a record that had
already been closed"* — so the line genuinely does land without the condition. The predicate was then
restored and the suite re-run.

**And it had to be built carefully to fail for the right reason.** The first version pre-loaded the
parent *with its lines*, and in the neutered run it failed with a raw `DbUpdateConcurrencyException`
instead: the same product was already on the record, so `Issue` updated an **existing line** that the
interleaved writer had since modified, and a line-level conflict fired before the parent was ever
consulted. The test now loads the parent **without** its lines, so the handler reads them fresh and the
only stale thing in play is the parent's status.

**Files.** `Features/Pharmacy/CaseSupply/CaseSupplyFeature.cs`,
`Features/Pharmacy/Destruction/DestructionBatchFeature.cs`,
`tests/.../Pharmacy/PharmacyWriteConcurrencyTests.cs`. No migration.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter "FullyQualifiedName~Concurrency"` —
**Failed: 0, Passed: 19, Skipped: 0** (18 before).

## HIS-158 · A recall can no longer be closed while doses are still unchased · 2026-09-23

Pharmacy computes `QuantityUnaccounted` and documents it in one sentence: *"What left the pharmacy and
nobody has accounted for. **This is what bars closure.**"* It is also honest that it is *"reported rather
than enforced here, because the recall record itself belongs to Inventory."*

Inventory's `CloseProductRecallCommandHandler` loaded the recall, called `recall.Close(...)` and mapped
`InvalidOperationException` to `Recall.CannotClose` — **a lifecycle guard (is this recall in a closable
state), not an accounting one.** So **the number that was supposed to bar closure was computed by one
module and never asked for by the other.**

### The contradiction this removes

**A closed recall and its own open follow-ups were both true, and they contradicted each other.** The
recall record said it had run its course; the follow-up rows said doses were still out there unchased.
Nothing reconciled the two, and the one that a regulator or a ward would read first was the closed one.

### What shipped

`CloseProductRecallCommandHandler` now asks, and refuses with `Recall.UnaccountedDoses` naming both the
outstanding quantity and the number of open follow-ups.

**With an override that records who, when and why**, because closure is sometimes a judgement call — a
ward that has physically gone, a patient who cannot be reached — and **the right answer to a judgement
call is to record it, not to forbid it and have it taken by editing the database instead.** The override
reason is appended to the closure note alongside the outstanding quantity, because "closed early" means
nothing without the number it was closed over. The original note survives rather than being replaced:
both are things a later reader needs.

**The reconciliation became a shared reader rather than a cross-module query.** Pharmacy's
`GetRecallReconciliationQueryHandler` now delegates to `RecallReconciliationReader`, which inventory
calls directly. Sending `GetRecallReconciliationQuery` through `ISender` instead would have put
`pharmacy:recalls:read` in front of an inventory user closing an inventory record — closure would have
failed for the wrong reason. Same shape as `UnpostedInventoryMovementReader` (HIS-156), and it keeps
**one** derivation of the number rather than two.

**Files.** `Features/Pharmacy/Recalls/RecallFollowUpFeature.cs` (reader extracted);
`Features/Inventory/Recalls/ProductRecallFeature.cs` (the `OverrideReason` parameter, the refusal and the
recorded note); `Application/DependencyInjection.cs`;
`tests/.../Pharmacy/ShortageAndRecallPipelineTests.cs` (three new `[RequiresPostgresFact]` tests and the
arrangement helper); `tests/.../Inventory/Recalls/ProductRecallTests.cs` and
`tests/.../Pharmacy/RecallClosureTests.cs` (constructor arity, plus a pointer saying where the new tests
live and why). **No migration** — the override is recorded in the existing closure note.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter "FullyQualifiedName~Recall"` —
**Failed: 0, Passed: 67, Skipped: 0** (64 before). **Skipped: 0 matters**: all three new tests are
`[RequiresPostgresFact]` and would have skipped silently while the run still printed "Passed!".

## HIS-157 · Maker-checker on journal entries is now enforced, not described · 2026-09-23

`ApproveJournalEntryCommand`'s doc comment claimed maker-checker, and a distinct
`billing:journal-entries:approve` permission was **the whole of it**. The command is `(Guid Id)`, it
carries no approver, and the handler did not even inject `ICurrentUserService` — **nothing compared
the drafter to whoever ran it.** One person holding both codes could draft, approve and post alone.

**What was checked before narrowing the claim, because it changes what the fix is.**
`JournalEntry : AuditableEntity`, so the interceptor stamps `CreatedBy` and `UpdatedBy` — **the
approver was always recoverable after the fact.** The defect was **prevention, not attribution**, which
is why this adds a refusal rather than an audit event.

**Ported from `PayrollRun`, not the expense claim.** `PayrollRun` stores `CreatedByUserId` on the
aggregate and checks it at every decision point; the expense claim only works because its command
happens to carry an approver. `JournalEntry` now does the same, and both decision points refuse:

| | error |
|---|---|
| the drafter approving | `JournalEntry.CannotApproveOwnEntry` |
| the drafter posting | `JournalEntry.CannotPostOwnEntry` |

**Post is guarded as well as Approve** because `PayrollRun` guards all three of its points and for the
same reason: posting is what makes an entry real in the ledger, and an approval obtained by any other
route must not leave the drafter free to post it themselves. **This does not require a third person** —
the approver may post, and a test asserts that.

**Why a typed `Guid` and not the `CreatedBy` string that already existed.** The interceptor writes
`currentUser.Username`, a **mutable display string**. A control comparing usernames stops working the
moment someone is renamed, and it fails **open** — the drafter would simply be let through. That is
also why this task needed a migration at all, which is what tripped the controller's budget stop and
sent HIS-173 ahead of it.

**Entries whose drafter cannot be determined:** **every journal entry that already exists.** The column
is new, so all historical rows are `NULL`, and both checks read `is not null &&` — a missing drafter is
not evidence that *this* approver drafted it. Those entries are approvable exactly as before, and a
test pins that. Their drafter is still recoverable by hand from `CreatedBy`; it is simply not something
a control can key on.

**Files.** `Domain/Entities/Billing/JournalEntry.cs` (`CreatedByUserId` + `Create` parameter);
`Features/Billing/JournalEntries/Commands/CreateJournalEntry/` (records it),
`.../ApproveJournalEntry/` (command comment + guard), `.../PostJournalEntry/` (guard);
`Migrations/20260923211228_JournalEntryCreatedByUserId`;
`tests/.../JournalEntries/JournalEntryMakerCheckerTests.cs` (new, 5 tests) and two existing test files
for constructor arity.

**Migration.** One nullable `uuid` column. **Folder before: 3 files, 143,364 lines (23.9 %). After:
5 files, 195,321 (32.6 %)** — headroom **404,679**, about seven or eight migrations, and well clear of
both the 500,000 squash trigger and the 600,000 cap. Measured in this task, not quoted from HIS-173.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~JournalEntry|FullyQualifiedName~MakerChecker"` — **Failed: 0, Passed: 59,
Skipped: 0** (54 before).

## HIS-173 · Baseline4, and the fresh database that could not be built · 2026-09-23

**A fresh database could not be created on this branch, and nothing had noticed.**

When `main` was merged into `inventory` (`84b825ff`) it brought
`20260913234330_AddPurchaseInvoiceGoodsReceiptLink`, dated **13 September**. This branch had squashed
to `20260922175616_Baseline3` on **22 September** without it, because it had never been here. **EF
applies migrations in id order**, so on an **empty** database the 13-September migration ran *first*,
and its opening `AddColumn` on `billing."PurchaseInvoices"` hit a schema Baseline3 had not created yet:

```
Npgsql.PostgresException : 3F000: schema "billing" does not exist
```

`Program.cs` migrates on every boot, so **a new deployment could not start** and a restored-from-empty
environment could not be rebuilt. An existing database was unaffected — it already had the schema, so
the mis-dated migration applied harmlessly out of order, which is exactly why this was invisible.

**The seven red `MigrationBaselineTests` were not a stale guard. Two of them were this defect.**
The task was written on the reading that the guard encoded a post-squash snapshot; teaching it
`baseline + N` would have turned seven honest reds green **while a fresh deployment still failed**.

### What shipped

**A fourth squash, which fixes both problems with one action.** A baseline is generated *now*, so its
id is later than every id it retires — the mis-dated migration is folded in and stops existing as a
separate, wrongly-ordered link. **There is nothing left to sort incorrectly.**

| | before | after |
|---|---|---|
| Migrations folder | **536,217 lines / 19 files** (89.4 % of budget) | **143,364 / 3** (23.9 %) |
| Headroom | 63,783 lines — one migration | **456,636 — eight or nine** |
| Baseline | `20260922175616_Baseline3` | `20260923204326_Baseline4` |
| Deploy chain | 6 scripts | **8** |
| `MigrationBaselineTests` | 10/17, seven red | **21/21** |

**New artefacts, one pair as the recipe requires:** `deploy/baseline-3-migration-ids.txt` (the 9
retired ids), `deploy/migrate-baseline-3-idempotent.sql`, `deploy/adopt-baseline-4.sql`. Both places
`deploy.yml` names scripts literally are updated — the `scp` source list and the `apply` calls.

**The six pg_trgm GIN indexes were carried by hand for the fourth time.** A baseline is generated from
the model, so an expression index with `gin_trgm_ops` is never in it, and dropping them breaks nothing
— the medication picker's `lower(name) LIKE '%term%'` simply becomes a sequential scan. The other
eight retired migrations were each checked for raw SQL: **all eight contain none**, so nothing else
needed carrying.

**`ApplicationDbContextModelSnapshot.cs` is byte-identical to the one it replaced** — same model, same
generator — which is HIS-141's drift check passing.

### The guard now expresses `baseline + N`, which was the task's original goal

Link 4 is added with its own constants, id list, script and adopt-constant assertions, and the chain
helper carries a database through all four links. **Two of link 4's assertions are deliberately unlike
links 1–3's, and they assert the anomaly rather than tolerate it:** this list does **not** start at the
previous baseline (it starts at the mis-dated id), and "link 3 ends before link 4 begins" cannot hold.
Both are commented with why, so the next person extending the chain reads the reason.

**The resurrection guard was proved by breaking it**, per this project's discipline: a stub migration
carrying a retired id was added, `MigrationsAssembly_StartsAtTheBaseline_AndContainsNoLegacyId` failed
with `Expected: 20260923204326_Baseline4 / Actual: 20260922175616_Baseline3`, and the stub was deleted.

### The controller's question, answered: it fails, at 500,000

`MigrationsFolder_IsNotYetDueForARoutineSquash` is new and **fails rather than warns**, because a
signal nobody must act on is precisely what sat unnoticed behind a narrow `--filter` for **thirty
tasks** (HIS-134). **500,000 introduces no new number** — it is the trigger the standing rule already
names — and it leaves about two migrations before the cap. One nullable column took this folder from
80.7 % to 89.4 % in a single task, so a guard that only spoke at 600,000 would leave no room to
*schedule* a squash rather than scramble one. `MigrationsFolder_StaysUnderTheLineBudget` is unchanged
at 600,000, exactly as the Scope required.

**Files.** `Migrations/20260923204326_Baseline4.cs` (+ Designer) replacing nine migrations;
`deploy/baseline-3-migration-ids.txt`, `deploy/migrate-baseline-3-idempotent.sql`,
`deploy/adopt-baseline-4.sql`; `.github/workflows/deploy.yml`; `MigrationBaselineTests.cs`;
`docs/backend/Shared/migrations.md`; `CHANGELOG.md`.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter "FullyQualifiedName~MigrationBaseline"`
— **Failed: 0, Passed: 21, Skipped: 0** (10/17 before). **Skipped: 0 is the load-bearing part**: most of
these are `[RequiresPostgresFact]`, and the two that prove the fix —
`AdoptScript_OnAnEmptyDatabase_DoesNothing_AndTheBaselineAppliesNormally` and
`FreshDatabase_FromTheBaseline_HasTheSchema_TheLegacyMigrationsProduce` — would have skipped silently
without a server while the run still printed "Passed!".

## HIS-156 · The reconciliation the ledger handler promised now has something to reconcile from · 2026-09-23

`InventoryCostToJournalHandler` skips posting when finance has not mapped the accounts, when no open
fiscal period covers the movement, or when the amount is zero. **Its reasoning is right and is not what
changed here:** *"A stock movement must never fail because bookkeeping is unconfigured — the inventory
ledger is the source of truth, and finance catching up afterwards is a reconciliation, not a lost
transaction."*

**The gap was one sentence of that comment.** Returning normally is a *successful* handle, so
`OutboxDispatcher` marks the row `Published` — and it selects only `Pending` or `Failed`. **The movement
never came back, so there was nothing for finance to catch up with.**

**The same was true of a fifth exit the block did not count.** When `CreateJournalEntryCommand` rejects
the posting, the handler's own comment said *"Deliberately not marked processed. A rejected posting
should come back on the next dispatcher sweep rather than being silently dropped."* It would not come
back either, for the identical reason. That comment is now corrected rather than left to mislead.

### The shape: derived, not recorded — and why

The task offered two and asked which. This is **a query that derives the set**, for three reasons:

1. **It cannot drift.** A stored pending-posting row is a second copy of an answer, and a second copy
   can disagree with the first — post an entry by hand and the row lingers; clear the row and the
   movement vanishes.
2. **The reason is recomputed, which is strictly more useful than the reason recorded.** A row written
   at the moment of the skip preserves why it failed *then*. Finance needs why it is blocked *now*: once
   the missing account is mapped, the same movement stops reporting `AccountsNotMapped` and starts
   reporting `ReadyToPost`. **That is the difference between a list of complaints and a work queue**,
   and a test asserts the transition.
3. **It costs no migration.** A new table would have added roughly 52,000 lines to a migrations folder
   that **crossed its squash threshold in the previous task** (HIS-155) — a real price, paid to store
   something already derivable.

**What made it possible without new schema:** `JournalEntry` has carried `SourceType` and `SourceId` all
along and **nothing ever passed them**, so every automated posting was indistinguishable from a manual
one. `CreateJournalEntryCommand` now accepts them, the inventory posting stamps
`("inventory", eventId)`, and "was this movement journalled?" becomes a lookup. A test proves the stamp
must match on **both** parts, so a hand-written entry carrying the same id in a different source cannot
hide a movement.

**Re-driving is setting the outbox row back to `Pending`, and nothing more.** The inbox guard is keyed
on the same event id and the skip branches deliberately never wrote an inbox row, so a skipped movement
runs again while a posted one cannot. `MarkForRedelivery` resets the attempt count on purpose: a
re-drive is a new decision by a person who believes the cause is fixed, and deserves a full budget
rather than the single attempt left over from the failure that led there. It also gives HIS-155's
dead letters a way back.

**Reasons reported:** `AccountsNotMapped`, `NoOpenFiscalPeriod`, `ZeroValue`, `Unreadable` (the envelope
the handler could not parse — one test covers it), and `ReadyToPost`. An `Absorbed` movement is the
receiving leg of an internal move and needs no accounts, so it is reported as "nothing to post" rather
than as a missing mapping.

**Files.** `Features/Billing/InventoryPosting/UnpostedInventoryMovementsFeature.cs` (new — the query,
the count, the re-drive command and the one shared derivation);
`Features/Billing/InventoryPosting/InventoryCostToJournalHandler.cs` (stamps its source; two comments
corrected); `Features/Billing/JournalEntries/Commands/CreateJournalEntry/` (command + handler pass the
source through); `Domain/Entities/Integration/OutboxMessage.cs` (`MarkForRedelivery`);
`Application/DependencyInjection.cs`; `Controllers/Billing/InventoryPostingGapsController.cs` (new —
list, count, re-drive); `tests/.../Billing/InventoryCostJournalGapTests.cs` (new, 10 tests).
**No migration** — the columns already existed.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Journal|FullyQualifiedName~InventoryCost"` — **Failed: 0, Passed: 69, Skipped: 0**
(59 before). The acceptance's *"no change to the success path, proven by an unchanged test"* is
`InventoryCostToJournalHandlerTests`, which is inside that filter and passed **untouched**.
`GreenLand.API.Tests` is **36/36**, which also proves the new controller satisfies HIS-148's
authorization guard.

## HIS-155 · A message that cannot succeed now stops being retried · 2026-09-23

`OutboxMessage.MarkFailed` incremented the attempt count and **nothing else** — no attempt budget, no
backoff, no terminal state. A poison row was retried **forever**.

**The failure mode was never "charges are lost".** It was **blockage and backlog**: a row spinning in
its own loop with nothing to lift it out and no signal that anything was wrong. The health check read
`Failed` as **Degraded**, justified entirely by *"it will be retried"* — which stayed true and stayed
useless.

**Why that matters more here than it looks.** This outbox is not only notifications.
`DispenseLineChargedDomainEvent` and the reversal/return credits each have **exactly one consumer**, an
outbox handler, and `Entities/Billing` holds 74 entities with **nothing matching charge, claim, payer,
patient or insurance** — there is no patient-billing module to fall back on, so **the outbox is the
whole road out of the building.** The asymmetry is the argument for the threshold: a stuck **charge** is
unbilled revenue someone finds at a month-end reconciliation; a stuck **credit** is **a patient billed
for a drug they handed back**, found by the patient.

> **Any dead-lettered `Pharmacy.Dispense*` message is a financial exception, not a retry.**

**Ported, not designed.** `WorkflowNotificationDelivery.MarkFailedAttempt` already had this and had it
right, so `MaxAttempts = 5`, the `AttemptCount >= MaxAttempts` cap and the `AddMinutes(Math.Pow(2,
AttemptCount))` curve are copied verbatim rather than reinvented — two retry conventions in one codebase
is how they drift. **A test drives both objects through the same failures and asserts they agree at
every step**, on attempt count, next attempt and terminal state, rather than comparing two private
constants.

**What changed:** `OutboxMessageStatus.DeadLettered`; a nullable `NextAttemptAt`; `IsDue(now)` mirroring
the sibling; `MarkPublished` clears the backoff; the dispatcher filters
`NextAttemptAt == null || NextAttemptAt <= now` **SQL-side**; and a dead letter logs at **Critical**,
separately from an ordinary retry, because it is not one.

**The health check now separates the two.** A dead letter is **Unhealthy**, checked first — one of them
outranks any number of ordinary retries, because the retries resolve themselves and it will not. Counts
for all three states are always in `Data`.

**The filter is SQL-side on purpose, and SQLite cannot translate it.** Filtering in memory after `Take`
would let a handful of backing-off rows occupy the whole batch and starve rows that are actually due,
and dead letters would be re-read on every poll forever. The SQLite provider **throws** on a
`DateTimeOffset` comparison, so the two dispatcher tests moved to `PostgresFixture` with their intent
unchanged. **HIS-147 established that bending a production query to suit the test provider had already
produced two user-facing defects**, and this is the same decision made the right way round.

**Files.** `Domain/Entities/Integration/OutboxMessage.cs`;
`Application/Common/Integration/OutboxDispatcher.cs`;
`Application/Common/HealthChecks/OutboxHealthCheck.cs`;
`Migrations/20260923201035_OutboxDeadLettering`;
`tests/.../Integration/OutboxDeadLetteringTests.cs` (new, 6 tests — 5 PostgreSQL, 1 pure-domain);
`tests/.../Integration/OutboxAndInboxTests.cs` (the two dispatcher tests removed, with a pointer).

**Migration.** One nullable `timestamp with time zone` column; the new enum value needs no schema change.
**Folder before: 17 files, 484,263 lines. After: 19 files, 536,217 lines — 89.4% of the 600,000 budget.**
**This has crossed the 500,000 squash mark**, which the standing rule names as the point to squash again.
(The block's own figure — *"347,946 lines across 11 files, 58%"* — predates the owner's merge `84b825ff`.)

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Outbox|FullyQualifiedName~Dispatcher"` — **Failed: 0, Passed: 26, Skipped: 0** (22
before). **Skipped: 0 matters here**: the five `[RequiresPostgresFact]` tests really ran, and a skip
would have read like a pass.

## HIS-154 · The person who orders the medicine is now checked, not just the person who hands it over · 2026-09-23

Pharmacy consults HR's credentialing data in three places before verifying and before dispensing.
`Features/Emr/MedicationOrders` contained **zero** files mentioning a privilege, a credential or a
licence. **So the pharmacist was checked and the prescriber was not.** HIS-098 shipped under the title
*"a licence, not a job title, is what makes dispensing lawful"* — the same sentence is at least as true
of prescribing.

`PrescribeMedicationCommandHandler` now consults `IPhysicianClinicalStatusProvider` before it writes
anything, refusing with `MedicationOrder.PrescriberNotActive` or
`MedicationOrder.PrescriberPrivilegesUnavailable` — the same shape as the encounter gate's
`Encounter.ProviderPrivilegesUnavailable`.

### The identity hop that would have made this gate do nothing

`MedicationOrder.PrescriberId` is `currentUser.UserId` — an **AppUser** id.
`IPhysicianClinicalStatusProvider.GetAsync` takes an **Employee** id. Passing one as the other compiles,
resolves nothing, returns `null` every time, **fails open every time**, and leaves a gate that enforces
nothing while every test it has passes. That is HIS-144's mistake exactly — a guard that passed 810/810
falsely. The caller's employee row is resolved first through `ICurrentEmployeeResolver`, and a test
asserts that **the employee id, not the user id, is what reaches the provider.**

### The fail-open decision the block demanded, and the pre-check's correction to it

The pre-check is right that the encounter gate has **two** fail-open exits and they are not alike:

| exit | behaviour | reason given |
|---|---|---|
| unresolvable provider | fail-**open** | **documented** — a provider reference is deliberately loose, and the check "must preserve that looseness rather than invent new FK enforcement" |
| employment status | fail-**closed** — tests positively for `"Active"` | — |
| privileges | fail-**open** — blocks only when *all* are one of three **named** statuses | **none stated** |

**Inherited deliberately:** the unresolvable-provider fail-open, for its documented reason, which
transfers. A deployment whose HR privileges are not loaded must not have **every prescription refused**;
that fails closed on *configuration* rather than on *credentials*, and takes a hospital's prescribing
down. Two tests pin this branch by name.

**Not inherited:** the privilege test's shape. This gate asks the **positive** question — block unless at
least one privilege is `Active` — so a status nobody here has heard of **refuses**.

### What the privilege `Status` values actually are (the pre-check asked)

**`PrivilegeGrantStatus` is a four-value C# enum**: `Active`, `Suspended`, `Revoked`, `Expired`. It is
**not** a catalogue table. So the encounter gate's list of three *is* exhaustive today — it is precisely
"everything that is not `Active`", and **exit 3 has no live hole.**

**But it is one enum member away from one, and the member would be added in HR.** The status crosses the
boundary into EMR as a **`string`** (`PhysicianPrivilegeStatus.Status`), so adding `Pending` or
`UnderReview` would compile everywhere, and a grant in that state would silently count as a licence to
prescribe. A test — `APrivilegeStatusThisCodeHasNeverHeardOf_IsRefusedRatherThanAccepted` — pins the
positive shape so this gate cannot drift into the negative one.

**Files.** `Features/Emr/MedicationOrders/Commands/PrescribeMedication/PrescribeMedicationCommandHandler.cs`;
`tests/.../MedicationOrders/MedicationOrderPrescriberCredentialTests.cs` (new, 9 tests);
`tests/.../TestDoubles/FakeClinicalCredentialing.cs` (new — two doubles whose defaults are "no employee"
and "no status", so the five existing construction sites behave exactly as before);
`tests/.../MedicationOrders/PrescribeMedicationCommandHandlerTests.cs` and
`tests/.../ClinicalReference/StructuredEntryRetrofitTests.cs` (constructor arity). **No migration** — no
schema change; this reads HR data that already exists.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~MedicationOrder|FullyQualifiedName~Credential"` — **Failed: 0, Passed: 56,
Skipped: 0** (47 before).

## HIS-152 · The FHIR door is no longer the unwatched one · 2026-09-23

Opening a patient's chart through the internal API wrote `emr.patient.chart_viewed`, or
`emr.patient.sensitive_chart_accessed` for a patient classified `Sensitive` or `Restricted`. Reading
**the same chart** through FHIR wrote **nothing**, across all five mapped resource handlers. An
integration engine could pull a colleague's medication history and the trail would not show that anyone
had looked.

**The five now write the same event**, sensitive branch included — `Patient`, `Encounter`, `Condition`,
`AllergyIntolerance`, `MedicationRequest`.

**One helper, not five copies.** `FhirChartAccessAudit.RecordAsync` holds the whole call, including the
branch on `ConfidentialityLevel`. HIS-151 in this same session was a rule stated twice that drifted
apart; five copies would drift faster, and the branch is exactly the part a sixth handler would forget.
Forgetting it is not a missing row — it is a **sensitive** access recorded as an ordinary one, which is
worse, because the trail then looks complete.

**The classification is read in the same query**, as a correlated sub-select on the four handlers that
already project `PatientId`, rather than a second round trip — HIS-129's query-count discipline would
have counted the extra one.

**Origin and session are not passed here**, because `AuditService` fills them from the request in flight
(HIS-153). **That is exactly why HIS-153 was taken first:** this block warned that these five would
otherwise become five more call sites that could not say where an export went, *"the hardest to go back
for, because by then the door looks watched."* The acceptance clause *"the events carry whatever
provenance HIS-153 made available"* is satisfied without these handlers knowing anything about it.

**The trail can now tell the two doors apart.** Each row carries
`{"door":"fhir","resourceType":"…"}` in its metadata, so *"the same chart was read twice — was one of
those an export?"* is answerable, which is the question this task exists to make askable.

---

### Two things the work turned up, neither fixed here

**1. The premise is stale: there are 14 FHIR read routes, not 5.** The controller's own doc comment says
*"Only 5 resources are mapped"*, and `FhirExportExpansionFeature.cs` declares **nine more**, all live
and controller-wired: `Observation` (vitals and lab), `Immunization`, `Procedure`,
`DiagnosticReport` (pathology and imaging), `MedicationAdministration`, `DocumentReference` — and
**`GetPatientSummaryBundleQuery`, the entire patient chart in one call**, gated on `emr:patients:read`.
**None of the nine audits anything.** Scope names five, so five is what shipped; **the audit story is
5 of 14 and the bundle is the urgent one**, because a whole-chart export that leaves no trace is the
worst case of the very defect this task addresses.

**2. Since HIS-149, the two doors now disagree about access, not just about auditing.** HIS-149 made the
internal chart read **refuse** a `Sensitive` or `Restricted` patient without `emr:patients:restricted:read`.
The FHIR route is gated on the base `emr:patients:read` only, so **a caller refused at
`/patients/{id}` can still export the same patient at `/emr/fhir/r4/Patient/{id}`** — and now with an
audit row saying so. Out of scope here says *"changing what FHIR returns"*, so this was recorded and not
gated; a test pins the current behaviour explicitly so the asymmetry is visible rather than assumed.

---

**Files.** `Features/Emr/Interoperability/FhirChartAccessAudit.cs` (new); the five handlers under
`Features/Emr/Interoperability/Queries/`;
`tests/.../Interoperability/FhirChartAccessAuditTests.cs` (new, 5 tests) and the five existing
per-handler test files updated for the new constructor arguments. No migration.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Fhir|FullyQualifiedName~Audit"` — **Failed: 0, Passed: 72, Skipped: 0** (67 before).

## HIS-153 · A clinical audit row can now say where it came from · 2026-09-23

The `AuditEvents` table has always had an `IpAddress` column. **Five of forty files filled it** — four
login handlers and `CsvExportResultFilter` — each because the address had been threaded through its own
command. So the audit trail could say where a **spreadsheet download** came from and **not where a
patient's chart was opened from.** There was no session column at all.

**Taken ahead of HIS-152**, which declares `Depends: HIS-153` and explains why: giving the five FHIR
handlers audit calls first would have created five more call sites with the same omission, and *"they
are the hardest to go back for, because by then the door looks watched."*

**Two premises in the block were already satisfied, and that made the task smaller and safer.**

1. **The correct way to source the address already exists here.** The block warns that the estate's
   other product reads `X-Forwarded-For` with no trust list, recording an attacker-chosen address.
   This repository has `IClientNetworkContextResolver` / `ClientNetworkContextResolver`, which reads
   `Connection.RemoteIpAddress` **after** `ForwardedHeadersMiddleware` has walked the chain, normalises
   IPv4-mapped IPv6, and states in its own doc comment that it *"deliberately does not re-parse
   X-Forwarded-For itself."* The trust list is configured, cleared-then-populated from
   `SessionSecuritySettings`, with a Production warning when it is empty. **So no new IP plumbing was
   written — the existing resolver is reused.**
2. **`SessionId` was already first-class on `ICurrentUserService`**, carried as the JWT `sid` claim.
   Only the audit *column* was missing.

**The trusted hop, as the block asked.** `SessionSecurity:TrustedNetworks = ["172.16.0.0/12"]` in
`appsettings.json` — the Docker bridge range the nginx sidecar sits on. `TrustedProxies` is
deliberately empty (*"rarely needed in this topology; prefer TrustedNetworks"*). `ForwardLimit` is left
at its default of **1**, so exactly **one hop** is believed: nginx. A forwarded address arriving from
anywhere else is ignored and the direct peer is recorded instead.

**The fix is in the service, not at forty call sites.** `AuditService` now takes `ICurrentUserService`
and fills `ipAddress` and `sessionId` from the request in flight **unless the caller passes them**. An
explicit argument still wins, which is what keeps the four authentication handlers right: they record
the address of an attempt made *before* anyone is authenticated. Both are `null` outside an HTTP
request, which is the honest answer for a background sweep — nothing was accessed from anywhere.

Doing it this way fixes all **52 call sites across 40 files** at once, including
`PatientChartViewed` / `SensitivePatientChartAccessed`, and **means the call sites HIS-152 is about to
add cannot have the hole** — which is the whole reason that task was sequenced behind this one.

**`SessionId` is indexed**, because the question it answers is a lookup: *"what else happened in this
session"* is the first thing asked after a suspicious row, and revoking the session is the action that
follows.

**Files.** `Common/Interfaces/ICurrentUserService.cs` (`IpAddress`);
`Infrastructure/Services/CurrentUserService.cs` (delegates to the resolver);
`Common/Interfaces/IAuditService.cs` and `Infrastructure/Services/AuditService.cs` (`sessionId`, and the
ambient fallback); `Domain/Entities/Shared/AuditEvent.cs` (`SessionId`);
`Persistence/Configurations/Shared/AuditEventConfiguration.cs` (the index);
`Migrations/20260923193300_AuditEventSessionId`; `tests/.../Common/AuditProvenanceTests.cs` (new, 8
tests) and four test doubles updated for the new members.

**Migration.** `20260923193300_AuditEventSessionId` — one nullable `uuid` column and one index, nothing
else, which also shows the model was otherwise in sync. **Folder before: 15 files, 432,299 lines.
After: 17 files, 484,263 lines — 80.7% of the 600,000 budget, and within 16,000 lines of the 500,000
squash mark, so the next migration crosses it.** Note this is nowhere near the 3 files / 140,571 lines
the TASKS.md banner still reports: the owner's merge `84b825ff` brought `main`'s migrations with it.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Audit|FullyQualifiedName~CurrentUser"` — **Failed: 0, Passed: 52, Skipped: 0** (44
before). Blast radius outside the filter: all auth handler tests pass, and `GreenLand.API.Tests` is
**36/36** — the only red is the known merge failure naming `SweepFirstDosesCommand`, which HIS-174
covers.

## HIS-151 · The two-witness rule on controlled destruction is now enforced, not described · 2026-09-23

`ControlledCustody` carries three distinct people: `CollectedByUserId`, `CollectionWitnessUserId` and
`DestructionWitnessUserId`. The doc comment on the third said it is *"never the same as the collection
witness's signature"*. **The only expression anywhere near that claim was a display property** —
`IsWitnessedEndToEnd` — **and it compared the destruction witness to the *collector*,** a different
field twenty lines away.

**So the comparison the comment named was made nowhere.** One person could witness both the collection
and the destruction of a controlled drug, and `IsWitnessedEndToEnd` returned **`true`**, reporting a
complete two-person chain.

**The fixed rule makes three comparisons**, at the moment the witness is recorded. All three are wanted;
the task was not to swap an operand:

| the destruction witness must differ from | status before |
|---|---|
| the person **destroying** | already enforced in `Destroy()` |
| the person who **collected** the quantity | made by the display property only, never by the domain |
| the person who **witnessed the collection** | **made nowhere at all** — this is the defect |

The shape is copied from `PharmacyBreakGlassAccess.Review()`, which refuses self-review the same way.
`ControlledDestructionFeature` gains a named error, `ControlledDestruction.WitnessIsCollectionWitness`,
beside its existing `WitnessIsCollector`, so an API caller gets a code it can act on rather than the
generic `Invalid` the `ArgumentException` catch produces.

**`IsWitnessedEndToEnd` is kept and now derives from the enforced rule** rather than stating a second
version of it — which is how the two drifted apart. A property was the wrong home for an invariant
regardless: it reports on records that are already saved, so at best it describes a breach after it has
happened.

**What the fix found, and it is the best part.** Two existing tests failed, and both were **using one
signature twice**:

- `PharmacySegregationOfDutiesTests.Destroyer_IsNotTheDestructionWitness` had Bob witness the
  collection and then the destruction.
- `ControlledCustodyTests.`**`TheDestructionChain_RunsShelfToCertificate_AndTakesTwoDifferentWitnesses`**
  passed `world.WitnessId` — the collection witness — as the destruction witness. **The test whose name
  asserts two different witnesses took one, and passed.** Both now use a third person, and both assert
  the refusal explicitly.

**The existing-records question, answered.** **No record that this rule would refuse can exist in
anything this repository ships:** no seeder, demo seeder or fixture creates a `ControlledDestruction` at
all — the only route is the live `CollectForDestruction` → `DestroyControlledStock` pair. A deployment's
own count cannot be taken from here (owner rule R-002 — this worker never runs the app or a production
database), so the query is recorded for whoever can:

```sql
SELECT count(*) FROM pharmacy."ControlledDestructions"
WHERE "DestructionWitnessUserId" = "CollectionWitnessUserId";
```

**And note what happens to any row it returns:** nothing is re-validated, because the rule fires only on
`Destroy()`. But such a row's `IsWitnessedEndToEnd` **flips from `true` to `false`** — which is the
correct direction and the point of the task: it stops reporting a complete chain where there is one
signature. That the shape occurs naturally is not a guess; **this repository's own test suite contained
two instances of it.**

**Files.** `Domain/Entities/Pharmacy/ControlledCustody.cs` (the rule, the derived property, the field
comment); `Features/Pharmacy/ControlledDrugs/ControlledDestructionFeature.cs` (the named error);
`tests/.../ControlledDestructionWitnessRuleTests.cs` (new, 7 tests);
`tests/.../ControlledCustodyTests.cs` and `tests/.../PharmacySegregationOfDutiesTests.cs` (a third
person, and the refusal asserted). No migration — no schema change; the three columns already existed.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Controlled|FullyQualifiedName~Destruction"` — **Failed: 0, Passed: 86, Skipped: 0**
(79 before; the two described above failed first, which is how they were found).

## HIS-150 · The guard that proves facility scoping is complete could see 11 of 170 · 2026-09-23

`FacilityScopeCoverageTests` narrowed its population to types **named `*ReportQuery`** or living under a
**`.Reports.` namespace**. Both halves are naming conventions that nothing enforces, so a request that
followed the *rule* but not the *habit* was invisible to the guard meant to cover it. It reported zero
offenders and meant almost nothing.

**The real population is 170**, not the 65 the task estimated — permission-gated requests exposing a
client-facing `Guid? FacilityId`. **88 of them said nothing at all** about how they are scoped.

**Why both original numbers were low.** They came from `grep -rl "Guid? FacilityId" --include=*Query.cs`,
which answers a question about *filenames* while the question was about *types*. It misses every
**command** (38 of the 88 carry a `FacilityId`), and every query declared inside a multi-type feature
file rather than its own `*Query.cs` — which is how inventory and pharmacy are written throughout. This
is the same failure as HIS-148 two tasks ago, where `[Authorize]` on a method and on a class were the
same bytes and opposite facts: **a grep over file text answering a question about declarations.**

**The fix** widens the population to the shape that matters and requires every member to answer, one of
three ways: `IFacilityScopedReportQuery`, `IInventoryFacilityScopedQuery`, or the new
`[CrossFacilityByDesign("reason")]`. Nothing's behaviour changes — that is the point. An invisible
population becomes a reviewed list, and the next request cannot be added without classifying itself.

**Final counts.**

| classification | count |
|---|---|
| `IInventoryFacilityScopedQuery` — inventory-scoped, on inventory's own cross-facility permission | **71** |
| `IFacilityScopedReportQuery` — restricted to the caller's facility | **11** |
| `[CrossFacilityByDesign]` — added by this task | **88** |
| **of which settled** | 67 |
| **of which `Pending = true`** | **21** |

**`Pending` is the honest half.** Most of the 88 are genuinely cross-facility, for two solid reasons:
a **command**'s `FacilityId` is the facility the record is written *for*, so scoping it would silently
**redirect the write** rather than narrow a read — a different and worse failure than over-disclosure
(38 requests); and a **policy query**'s `FacilityId` selects *whose* configuration to read, gated by the
same permission as the save beside it (17). Another 12 are admin-managed master data keyed by facility.

But **21 are ordinary reads over people, money and analytics that almost certainly should be
facility-scoped, are not, and had never been decided either way.** Calling those "by design" would be
untrue, so they declare `Pending = true` and a test counts them — the backlog is a number in a test
result, not a paragraph in a document nobody opens, and **if the count ever rises, a new query joined
the backlog instead of deciding.**

**The concrete one, and the answer to the task's item 1: HR permission codes are *not* facility-bound.**
A grant is `(User, Role) → Permission` with no facility dimension anywhere — `ICurrentUserService` has
no facility concept at all and says so in its own doc comment, and `UserRole`/`RolePermission` carry no
`FacilityId`. A caller's facility is *derived*, from their linked employee's current position, and only
consulted for requests that opt in. So the task's second branch is the true one:
**`ListEmployeesQuery` lists another facility's staff to anyone holding `hr:employees:read`** —
`ListEmployeesQueryHandler` applies the filter only `if (request.FacilityId is not null)`, and the old
guard could not see the query at all. It is now `Pending`, and a test asserts by name that it is one of
the types the old filter missed.

**The demonstration, done without lying to the test.** The acceptance asked for a renamed type to show
the old guard still passing while the new one fails. Renaming production code for a test's benefit is
its own small dishonesty, so the proof is done by asking **both questions of the real assembly** and
showing the answers differ, with `ListEmployeesQuery` asserted by name as a type the old filter never
examined. If that test ever fails with an empty set, the two guards have converged and the widened one
has stopped earning its keep.

**One more thing the widening caught, fittingly.** Two distinct types are both named
`ListCostCentersQuery` — one in Billing, one in HR — and only HR's carries a `FacilityId`. A
name-keyed script cannot tell them apart. **The task about name-based filters failing was itself
delayed by a name-based filter failing.**

**Files.** `Common/Messaging/CrossFacilityByDesignAttribute.cs` (new); 69 request types across HR,
Inventory and Pharmacy (attribute only — no behaviour, no property, no handler changed);
`tests/.../Common/Behaviors/FacilityScopeCoverageTests.cs` (widened guard, the old narrower one kept
alongside it, plus the old-filter demonstration, a reason-is-not-empty check, and the pending count).
No migration.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter "FullyQualifiedName~FacilityScope"`
— **Failed: 0, Passed: 60, Skipped: 0** (58 before, and the widened guard failed with all 88 named
before classification).

## HIS-149 · A patient classified confidential is now read differently, not just audited differently · 2026-09-23

`PatientConfidentialityLevel` has three levels and a doc comment naming the real case — *"e.g. a staff
member registered as a patient"*. The classification was complete: an enum, a guarded
`Patient.ClassifyConfidentiality`, a domain event, a command and a screen. **Only the enforcement was
missing.** Classifying a patient changed the name of one audit row and **nothing a caller could see.**

**Three read paths return a patient, and all three were open.**

| path | what it did before |
|---|---|
| `GetPatientByIdQuery` | projected the whole chart — MRN, national ID, passport, phone, address, guardian — and *then* computed `isSensitive` to choose between two audit event names. **The full DTO went back either way.** |
| `SearchPatientsQuery` | eight `.Where` clauses, **none on `ConfidentialityLevel`**, and **no audit event at all**. Returned MRN, national ID, phone, date of birth **and the patient's current ward and bed**. |
| `PatientMedicationProfileSearchProvider` | the pharmacy command palette. Name and MRN under **`pharmacy:orders:read`** — not an EMR permission — with no check and no trail. |

The third is the one a partial fix forgets, precisely because it is neither in the EMR feature folder
nor behind an EMR permission. For the case the classification exists for, the second is the worst:
**a colleague's ward and bed number, reachable by typing a surname, leaving no record.**

**The fix** is a permission tier, `emr:patients:restricted:read`, checked in all three.

**Two different remedies, deliberately.** The chart read is **refused**; the two search paths
**redact**. A patient who cannot be found is looked up another way — a way with fewer controls on it —
so a search hit stays visible and says what it is and which permission would open it. A chart that
opened half-empty would invite exactly that workaround.

**What a redacted search row keeps and loses.** The **name stays**: the searcher typed it, so
withholding it protects nothing and makes the row unusable. What goes is everything they did not
already have — the identifiers, the other name spellings, the date of birth, and above all **where the
patient currently is**: ward, bed, and last encounter.

**The threshold is `Sensitive` as well as `Restricted`**, one level lower than HR's precedent. HR
gates only at `Restricted` because it has four levels below it; this enum has three and the middle one
is *named* `Sensitive`. Leaving it out would have left it doing what this task exists to stop it
doing.

**The port, named as the block asked.** `GetPatientById` copies
**`DownloadEmployeeDocumentQueryHandler`**, the one of the four in-solution precedents that enforces a
level as *"a real access gate"* — including its rule that **the denial is audited too**, which here is
the event an information-governance team actually goes looking for. The two search paths copy
**`ListGrievancesQueryHandler`**: collect the confidential rows after the page materialises, redact
them all when the tier is absent, write the audit naming the ids when it is present and they were
therefore really seen. No audit is written when rows were redacted — an audit trail of non-disclosures
buries the disclosures inside it — and none from the palette, which fires on every keystroke.

**Files.** `Features/Emr/Patients/DTOs/PatientDto.cs` (the tier constant);
`PatientSearchResultDto.cs` (`WithConfidentialFieldsRedacted`);
`Queries/GetPatientById/GetPatientByIdQueryHandler.cs`;
`Queries/SearchPatients/SearchPatientsQueryHandler.cs`; `Features/Search/PharmacySearchProviders.cs`;
`Persistence/Seed/IdentitySeeder.cs` (catalogue entry, and `EmrPermissions` widened to `internal` so a
test can prove the code is grantable — a gate nobody can pass is how a hospital ends up sharing one
account); `tests/.../PatientConfidentialityAccessTests.cs` (new, 15 tests);
`SearchPatientsQueryHandlerTests.cs` and `GlobalSearchTests.cs` (constructor arity). No migration —
the column and the enum already existed.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter "FullyQualifiedName~Patient|FullyQualifiedName~Confidential"`
— **Failed: 0, Passed: 159, Skipped: 0**.

## HIS-148 · An endpoint that forgets to say who may call it is now refused · 2026-09-23

Nothing caught a controller that forgot its `[Authorize]` attribute. Every controller in this API
carries one today, but that is **297 separate decisions**, and ASP.NET's default is the opposite of
what this system wants: a controller with no attribute is **anonymous**. The 298th controller was one
forgotten line away from being public, and the build, the tests and CI would all have stayed green.

**The fix** is a fallback authorization policy in `AddIdentity`. It applies *only* where nothing else
is declared, so all 297 existing attributes keep their own policies and behave exactly as before;
what changes is that silence now means **refused** instead of **open**, and anything that must stay
reachable has to say so out loud.

**What that flushed out, which is the more valuable half of this task.** The premise — "297 of 297
controllers carry `[Authorize]` and `AllowAnonymous` appears nowhere" — was measured by grepping
file *contents*, and file contents include method-level attributes. **`AuthController` matched the
grep while its class is unattributed.** It decides per action, and **eight** of its actions must
answer before the caller has a token:

| Action | Why it cannot require a token |
|---|---|
| `login`, `mfa/verify` | this is where a token comes from |
| `forgot-password`, `reset-password` | reached by someone who cannot sign in; the reset token in the body is the authorization |
| `passkeys/login/begin`, `passkeys/login/complete` | the pre-authentication halves of passkey sign-in |
| `refresh` | silent renewal runs **precisely when the access token has expired**; requiring one would deadlock every session at the access-token lifetime. The refresh cookie plus the CSRF header check are its own authorization |
| `logout` | works off the refresh cookie; an expired session must still be able to end itself rather than leave its cookies behind |

Shipped without noticing, the fallback would have made **signing in itself require a sign-in**.

**And it was fixed the narrow way on purpose.** One `[AllowAnonymous]` on the class would have been
the obvious edit and a serious hole: in ASP.NET a class-level `[AllowAnonymous]` **beats** a
method-level `[Authorize]`, so it would have opened `/auth/me`, the MFA setup pair, and every
passkey and session-management endpoint on the same controller. Each of the eight says so for itself,
and a test asserts that the class has no `[AllowAnonymous]` and that the open set is exactly those
eight by name.

**What the other two endpoint groups do now:**

- **Health probes** — `/health/live` and `/health/ready` are now explicitly `AllowAnonymous`. This is
  **required, not a convenience**: `deploy.yml:242` waits on `curl -sf http://localhost:8080/health/ready`
  with no token, so without it every rollout's readiness gate would 401 and never complete. They
  expose almost nothing by design — `/health/live` runs no checks at all (`Predicate = _ => false`),
  `/health/ready` only those tagged `ready`, and both answer with a status word.
- **OpenAPI** — `MapOpenApi()` is `AllowAnonymous` so the Swagger UI can read its own schema, which
  the browser fetches without a bearer token. This opens nothing deployed: the whole block is inside
  `if (app.Environment.IsDevelopment())` and the endpoint is not mapped anywhere else.

Those three are the **entire** endpoint surface — `Program.cs` maps controllers, the two health
checks and OpenAPI, and nothing else. No minimal-API endpoint, hub or fallback exists to be caught.

**The test asks the question per action, not per controller**, because the controller is not the unit
that carries the decision — `AuthController` is the proof, and the first version of this test, which
looked only at class level, reported it as undeclared when in fact all of its actions are decided.

**Files.** `Infrastructure/GreenLand.Identity/DependencyInjection.cs` (fallback policy);
`Presentation/GreenLand.API/Program.cs` (health probes and OpenAPI);
`Presentation/GreenLand.API/Controllers/Shared/AuthController.cs` (eight method-level
`[AllowAnonymous]`); `tests/GreenLand.API.Tests/Middleware/AuthorizationFallbackTests.cs` (new, 7
tests); `tests/GreenLand.API.Tests/GreenLand.API.Tests.csproj` (`Microsoft.AspNetCore.TestHost`).
No migration.

**Why the tests are shaped as they are.** A `WebApplicationFactory` over the real application would
pull the whole DI graph including the `DbContext`, which would make this project's Verify need a
database and break owner rule R-002. So the halves are proven separately: two tests read the
`AuthorizationOptions` **our own registration** produces (the fallback exists and denies anonymous;
the *default* policy is untouched, so no existing attribute is silently re-interpreted), and two run
a **minimal TestServer pipeline** carrying the same policy, showing an unattributed endpoint is
refused **before its handler runs** — a 401 after the work has happened would still have leaked it —
and that an `AllowAnonymous` one still answers, which is the health probes' guarantee.

**Verified.** `dotnet build GreenLand.slnx -c Release` — 0 errors. `dotnet test tests/GreenLand.API.Tests
-c Release --no-build` — **Failed: 0, Passed: 36, Skipped: 0**.

## HIS-147 · "Newest first" now means newest first · 2026-09-23

The notification inbox ordered by `Id`. Ids are `Guid.CreateVersion7()`, which is time-ordered **to
the millisecond and random below it** — so any two notifications created in the same millisecond came
back in arbitrary order from a list that promises "newest first". That is not a rare case: it is
**every fan-out and every batch the outbox dispatches together**.

The visible symptom was `NotificationCentreTests` failing in roughly **two whole-suite runs in five**,
which every task's LOG then had to explain away. The explaining-away was the real risk, because
HIS-134's whole-suite evidence rule depends on a clean result meaning something.

**The root cause is a workaround that leaked into production.** The old code said so itself:

> *"Ids are time-ordered (v7), so this is newest-first without a timestamp ORDER BY, which the SQLite
> provider the tests run on cannot translate for a DateTimeOffset."*

The limitation is real — SQLite throws `NotSupportedException` outright, confirmed by experiment. But
it is a fact about the **test provider**, not about what an inbox owes a user, and **bending the
production query to suit it produced a user-facing defect**. This is the second such defect this
session: HIS-143's reservation number overflowed a `varchar(32)` for the same underlying reason — a
constraint SQLite does not enforce, so nobody saw it.

**The fix.** `ListMyNotificationsQueryHandler` orders by `CreatedAt` descending, **with `Id`
descending as the stated tie-break**. The tie-break is not pretend time ordering — nothing is, below a
millisecond — it is there so a paged list has **one** defined order, because without it a row can
appear on two pages or on neither.

**The seed helper had been hiding it.** `Seed(..., createdAt)` accepted a timestamp and **silently
discarded it**, so three rows the test believed were three minutes apart were really created
microseconds apart, and the assertion was testing the random tail of a GUID. It now applies the
timestamp it was given. A helper that quietly drops an argument is why this took ten whole-suite runs
to pin down. **After reconciling with `main` the helper takes no timestamp at all** — see the
reconciliation note below — because nothing this SQLite test asserts depends on the order rows were
written in any more.

**Proved by construction, not by repetition.** The controller's pre-check was right that consecutive
passes prove little here — at two failures in five, three clean runs happen by luck about one time in
four. So the collision is **built**: two rows whose id order and creation order deliberately disagree,
which makes Id-ordering wrong **every time**. With the old ordering restored, that test fails; with
the fix, it passes. Repeated runs came afterwards as a sanity check.

Worth being exact about which test does what: **one** of the three catches the bug (the inversion).
The tie-break test and the minutes-apart test pass under both orderings — they are regression guards,
not proof.

**These tests run against PostgreSQL**, because the fixed query cannot execute on SQLite at all. That
is the same answer HIS-125, HIS-129 and HIS-143 reached: assert behaviour where the behaviour is real.

**Scope item 3, counted: `Id`-descending appears as an ordering — usually meaning "newest first" —
in 71 places across the Application layer.** They share this exact weakness. For most lists a
sub-millisecond tie swaps two rows and nobody notices; it matters wherever rows are **created in
batches**, which is what made the inbox visible. Not changed here, and recorded as a follow-up with
the number rather than swept.

Backend: `NotificationCentre.cs` orders by `CreatedAt` then `Id`, with the reasoning and the
retired workaround written down. **No entity, no configuration and no migration.**

Tests: new `NotificationCentreInboxOrderingTests` (3, PostgreSQL-backed); `NotificationCentreTests`'s
seed helper no longer pretends to order anything, and its inbox-listing assertions move to the new
class, leaving the badge and mark-all halves where they were.

**Reconciled with a fix `main` had already made to the same symptom, which did not fix the defect.**
The owner merged `main` into `inventory` while this was in progress, so this work was rebased onto it.
That merge had already touched both files: it removed `Seed`'s `createdAt` argument, added a
`Thread.Sleep(2)` so each row lands in its own millisecond, and **left the query ordering by `Id`**.
Its comment describes the millisecond problem accurately and calls the sleep *"the production
mechanism rather than a stand-in for it"* — but production notifications fan out **inside** a
millisecond, so spacing the writes makes the test pass by avoiding the one case that matters. The
user-facing defect was untouched, which is what this task exists to fix.

What was kept from `main` and what was not: its `ISelfScopedRequest` additions and its simpler
three-argument `Seed` signature stay; so does its sharper description of the mechanism. The
`Thread.Sleep(2)` goes, because this fix makes it dead — the SQLite test no longer asserts any
ordering, so it has nothing to space out, and the same-millisecond case is now **constructed** in the
PostgreSQL tests instead of slept around. The reasoning is written into the helper's own doc comment
so the next reader sees why the sleep left.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~NotificationCentre"` — **7/7, Skipped: 0** (4 before this task), **five
consecutive clean runs**, and **7/7 again after the rebase** onto the merge.

**On the whole-suite number, which the merge changed under this task.** After rebasing:
**Failed: 9, Passed: 2997, Total: 3006**. **None of the nine are this task's** — verified rather than
asserted, by checking out the merge commit itself and running them there, where the same nine fail
identically: seven `MigrationBaselineTests`, `PermissionCoverageTests`, and
`CdsAlertFatigueRuleTests`. They arrived with the merge and are reported as a blocker rather than
fixed here.

**And one long-standing red is gone:** `ClinicalReference.VisitReasonSeed_CoversEveryDepartment`,
failing since HIS-029 and explained away in every LOG entry for weeks, **passes on the merged base**.
`main` fixed it.

## HIS-146 · The app everyone is working on is finally linted and tested by CI · 2026-09-23

`his-pharmacy` appeared in **no workflow file in this repository**. It has been the app under active
development for two entire phases and carries the **largest spec suite in the repo** — 30 files, 132
specs, more than `his-shared` (25) or `his-inventory` (23) — and CI had never executed one of them.

**What was already covered, so this does not duplicate it.** The images job builds the frontend image
on every push and `frontend/Dockerfile` copies `dist/his-pharmacy/browser`, so pharmacy **was**
compiled. A build break would have been caught. A lint violation or a failing spec would not.

**The same shape the backend already paid for, and `ci.yml` says so about itself.** Eight lines into
the backend job: the line-budget guard *"had been failing for thirty tasks"* because the step that
would have run it was filtered to `~Inventory`. The frontend job carried the identical
`-p his-shared his-inventory` scope, written when inventory was the active app, and nobody revisited
it when pharmacy became one. Three tasks running now — HIS-134, HIS-145, this — have found the same
thing by asking *"does anything automatic run this?"* rather than *"does this exist?"*.

**The job name was accurate and would have become a lie**, so it changed with the scope:
*"Frontend · his-shared + his-inventory + his-pharmacy lint and test; his-inventory build"*.

**The added runtime, measured rather than estimated** — three runs, all with `--skip-nx-cache` so the
comparison is fair:

| Scope | Time |
|---|---|
| `his-shared his-inventory` (before) | **40 s** |
| `+ his-pharmacy` (now) | **81 s** |
| `+ the other four apps` | **127 s** |

So pharmacy costs **+41 s**. All three runs pass.

**On the other four apps — his-emr, his-hr, his-billing, his-lab — and the recommendation.** They
hold **6 spec files between them** and would add **+46 s**, which is *more* than pharmacy's 30 files
cost. That is the useful finding: almost all of it is **per-project lint and startup overhead, not
per-spec**, so the marginal cost of an app is roughly fixed regardless of how much it tests.

**Recommendation: add them, but as their own task, not silently here.** The blindness is identical to
the one this task fixes and 46 seconds is cheap. But what it would buy is **lint coverage almost
entirely** — six specs across four apps is close to no test coverage — so it should be planned
alongside the real gap, which is that those apps have no specs, rather than presented as having made
them safe.

**No production build was added for pharmacy**, deliberately: the images job already compiles it the
way the deploy does, and a second build would be runtime spent twice for the same answer. The
existing `his-inventory` production build is left exactly as it was, with a comment saying why.

**Adding pharmacy did not make the job fail** — lint clean, 132/132 specs — so there was no finding to
report under that head.

CI: `ci.yml`'s frontend job gains `his-pharmacy` in its `run-many -t lint test` scope, a renamed job,
and comments recording why the production build stays where it is.

**HIS-132’s own guard caught this task**, which is the best evidence it works. The whole-suite run
went red on `PharmacyPlanCoverageTests`: this entry names `his-pharmacy`, so HIS-146 counts as a
pharmacy task, and the phase table stopped at HIS-132. The plan doc gains a **phase 17 row marked in
progress**, listing what has shipped so far. The lesson is in the doc now too — **a phase row goes in
when its first task ships, not when the phase ends**.

**No source file changed**, so nothing this repository ships behaves differently.

Verify: `cd frontend && npx nx run-many -t lint test -p his-shared his-inventory his-pharmacy` —
**green for 3 projects**: lint clean, **355 specs** (122 + 101 + 132).

## HIS-145 · The drift check stops depending on somebody remembering · 2026-09-23

`has-pending-model-changes` appeared **zero times across all three workflow files**. Every task's LOG
records running it by hand — so the check was real, it was run, and it had **never once been run by a
push**. That is precisely the state the migration line-budget guard was in before HIS-134 moved it
into CI, and the only difference was that the worker had been diligent. **Diligence is not a gate.**

The step now sits beside the standing guards, for the reason HIS-134 wrote eight lines above where
this belonged: those are the checks that catch drift rather than describe a feature, and so are
exactly the ones a feature-shaped filter misses.

**It reports three outcomes, not two.** Clean, drifted, or *could not run* — and the third fails
loudly rather than passing. That is the same lesson as the Postgres step above it, which fails when
its service container never came up because otherwise its tests skip silently and the job goes green
proving nothing. A drift check that cannot run must not read like one that found nothing.

**The failure says what to do.** It names `ApplicationDbContext` and prints the exact
`dotnet ef migrations add` command, options and all.

**Proven, both halves.** A deliberate property was added to `LotAllocation`; the check reported
*"Changes have been made to the model since the last migration"* and the step's own logic resolved to
a failure. The property was reverted; the check reported *"No changes have been made to the model"*
and the logic resolved to a pass. A guard nobody has watched fail is an assertion — the same standard
HIS-143 was held to by breaking its fix.

**The repository is not drifted today.** No migration is needed, so this costs nothing now. If one
were: the folder is at **347,946 lines across 11 files, 58%** of HIS-135's 600,000 budget, and recent
migrations have run about **51,000 lines each**, so a new one would take it to roughly **399,000
(66%)** — still clear of the 500,000 mark where HIS-141's squash routine becomes due.

**The added CI runtime, stated plainly because the neighbouring guard's justification is "seconds of
runtime".** The check is **~33 s** locally with `--no-build` (most of it loading the startup
project's host), plus **~10–20 s** to install the pinned `dotnet-ef`. So roughly **a minute**, not
seconds. Worth it for a check that would otherwise run only when somebody remembers, but it is not
free and pretending otherwise would misrepresent it.

CI: `ci.yml` gains an `Install dotnet-ef` step (pinned to 10.0.11, matching the EF packages) and a
`Migration drift (ApplicationDbContext)` step, both in the backend job after the standing guards and
**deliberately not behind** the manual-only full-suite gate — the check needs no database, only the
build output.

**No source file changed**, so nothing this repository ships behaves differently.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet ef migrations
has-pending-model-changes --project src/Infrastructure/GreenLand.Persistence --startup-project
src/Presentation/GreenLand.API` — build **0 errors**; **"No changes have been made to the model since
the last migration."**

## HIS-144 · A custody chain that names every lot it came from · 2026-09-23

HIS-106 gave a dispense line one `LotAllocation` per lot and kept `DispenseLine.StockLotId`
populated with the **primary** lot, so every reader written before allocations existed still saw a
real lot and nothing broke. Its own log then said which reader mattered most and should be the next
task's first stop: **the controlled register**. A controlled drug dispensed from two lots had its
custody chain recorded against one of them.

For a single-lot line — every line in existence today — the register was exactly correct. For a
multi-lot line it recorded one lot and omitted the others, and a controlled-drug custody chain that
omits a lot is the one record in this module whose entire purpose is to be complete.

**The load-bearing decision, and the one that would have made this worse instead of better.** A
`LotAllocation`'s quantity is in **stock** units — the entity's own words: *"20 tablets of a
10-tablet box is 2 here"* — while the register has always recorded the line's **dispensing**
quantity and **carries no unit field of its own**. Posting allocation quantities per lot, which is
the obvious implementation, would have quietly changed every controlled entry from tablets into
boxes. So the line's quantity is **apportioned** in the allocations' proportions, and the **last lot
takes the remainder** so the entries sum to the line exactly rather than to a rounded figure. A
register that loses a tablet to rounding is not a register.

- **One entry per lot, with that lot's share and that lot's ledger row**, in `RecordDispenseAsync`.
- **The reversal undoes each lot's own issue.** It now matches the issue entry **by lot** rather than
  taking the first for the line, so a multi-lot correction unwinds per lot instead of unwinding one
  lot twice and another never. A single-lot line has exactly one issue and matches either way.
- **Signatures are untouched.** HIS-090's attestation shape is not re-invented per lot: the same
  performer and witness sign every entry the line produces, and who signs has not changed.
- **A single-lot line is byte-for-byte what it was**, and so is a line with no allocations at all —
  every line written before HIS-106, and every item that is not lot-tracked. Both have tests.

**The guard HIS-106 asked for**, in the shape of HIS-104's child-insert guard rather than a new
design. It refuses, at the save boundary, a dispense line that **names a lot but has no allocation**.

The rule is deliberately "names a lot" and not "has allocations": a line for an item that is not
lot-tracked legitimately has neither, because `DispenseFeature` allocates only when the policy
actually chose a lot. Refusing every unallocated line would have broken the path the guard exists to
protect, so it asks the narrower and correct question — **if this line says it came from a lot, it has
to say which lots.**

**And the guard caught the thing it was written for, after first passing for the wrong reason.** With
it registered only in production DI the pharmacy suite ran **810/810 green** — because the test
fixtures build their own interceptor list, so nothing exercised it. That is the same trap HIS-134
recorded as *"the guard is somewhere that runs"*. Registered in both fixtures, it immediately refused
**four test files** whose seed paths constructed exactly the shape HIS-106 predicted: *"a
`DispenseLine` created directly without `AllocateLots`"* — `PharmacyScanTests`,
`DispenseReversalTests`, `ReturnPipelineTests` and `DispenseLabelTests`, sixteen tests between them.
Each now states its single lot as one share; the label test also keeps a line with **no** lot
untouched, which is what proves the guard does not fire on the not-lot-tracked path.

**Interceptor ordering, confirmed as scope item 4 requires.** The new guard is registered beside
`ChildInsertGuardInterceptor`, ahead of audit → outbox → dispatch, and the order HIS-049 and HIS-104
established still holds: both guards only **read** the change tracker and never write to it, so a
refused row is refused before anything stamps it, rotates a concurrency token on it, or stages an
integration message announcing a change that is not going to happen.

Backend: `ControlledDrugRegistrar` gains `CustodyShares` and uses it in `RecordDispenseAsync` and
`RecordDispenseReversalAsync`; new `DispenseLineAllocationGuardInterceptor`, registered in
`Persistence/DependencyInjection` and in both test fixtures. **No entity, no configuration and no
migration.**

Tests: new `ControlledMultiLotCustodyTests` (7) — a single-lot line unchanged in every field, a line
with no allocations unchanged, one entry per lot with the right share, an uneven split still summing
to the line, the guard refusing a lot-without-allocation, the guard **not** firing on a line with no
lot, and an allocated line saving normally. `PharmacyScanTests` and `DispenseReversalTests` state
their single lot as one share.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Controlled|FullyQualifiedName~LotAllocation"` — **63/63** (56 before this task).

## HIS-143 · Every verified order can claim its stock again · 2026-09-23

A production defect, found by HIS-125 and fixed here. `InventoryStockGateway.ReserveAsync` built the
reservation number as `"RSV-" + sourceKey` into a column declared `HasMaxLength(32)`. Pharmacy's key
is `PHARM-ORD-{id:N}` — 42 characters, so the number was 46 — and PostgreSQL refused it with
**`22001: value too long for type character varying(32)`** on **every verified inpatient order**.
That is HIS-074's "a verified order claims its stock": the hold placed inside the verification
transaction, failing on a real deployment every single time.

**Why nobody had seen it, which is the part that generalises.** Every reservation test ran on SQLite,
and **SQLite does not enforce varchar lengths at all**. The path had never once executed against a
database that would refuse it. Worse, `PharmacyReservationTests` asserted
`"RSV-PHARM-ORD-" + the full guid` — **a 46-character number that no real database could ever have
stored**. The test did not merely miss the bug; it demanded it.

**Option (3), fixing the class rather than the instance.** Three options were on the table: shorten
pharmacy's key, widen the column, or bound the number inside `ReserveAsync`. The third was taken,
and the measurement is why: **every source key in the codebase is 41 to 77 characters** —
`PHARM-CU-`, `PHARM-DL-`, `-L2` and `-REV` suffixes, `CONTROLLED-DESTRUCTION:`, and
`DESTRUCTION:{batch}:{line}` at 77. Shortening one key would have left six traps. Widening the
column means a migration on a **uniquely indexed** column and still leaves the next long key to find
the new limit.

**The number stays readable, because people read it.** `RSV-` + the first 19 characters of the key +
`-` + 8 hex of a SHA-256 over the *whole* key, exactly 32. A bare hash would fit equally well and
tell whoever is looking at a hold nothing about what it holds. The hash is over the whole key, not
the truncated part, so two orders sharing a prefix cannot collapse onto one number — which would have
made two different orders share a hold.

**Nothing already numbered changes, and that is provable rather than hoped.** A key that already fits
is returned untouched, and **every reservation that exists today necessarily fits** — a longer one
could never have been inserted. So no existing hold is orphaned and no replay stops finding the
reservation it made. The new form only ever applies to keys that previously could not be stored at
all.

**The number doubles as the idempotency key**, so it must be deterministic: a replay looks up the
active reservation by it. Tested directly, and tested through a real reserve-then-replay against
PostgreSQL.

**The regression test is `[RequiresPostgresFact]`, and the fix was proven by breaking it.** A SQLite
test cannot observe a column-length constraint, so a green one would prove nothing and would rebuild
the exact blindness that hid this. To confirm the test actually pins the bug, the bound was
temporarily removed and the suite re-run: both PostgreSQL tests failed with
`Npgsql.PostgresException : 22001: value too long for type character varying(32)` — the production
error, reproduced — before the fix was restored.

Backend: `InventoryStockGateway.ReservationNumber` (new, public and static so it is one source of
truth for callers and tests alike); `ReserveAsync` uses it. **No entity, no configuration and no
migration** — deliberately: option (2) would have needed one.

Tests: new `ReservationNumberTests` (7) — five that need no database (a fitting key returned
untouched, the real pharmacy key fitting and staying recognisable, every key shape in the codebase
fitting, determinism, and two prefix-sharing keys staying distinct) and **two
`[RequiresPostgresFact]`**: the pharmacy key no longer overflowing, and a replay finding the same
hold rather than placing a second. `PharmacyReservationTests` no longer asserts the impossible
number, with a comment saying what it used to demand and why SQLite let it.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Reservation|FullyQualifiedName~StockRe"` — **38/38, Skipped: 0**. The zero is the
point: `[RequiresPostgresFact]` skips silently without a server, and a skip reads like a pass.

## HIS-132 · A table that cannot go stale again · 2026-09-23

Phase 16's close-out. The controller cut the block first: "docs only" breaks owner rule R-002, the
Phase 15 write-up already existed, and the Phase 17 candidate list belongs to the controller under
R-016. What was left is a guard, a doc brought up to date, and a gaps list re-derived by reading the
module rather than copied forward.

**The guard is the code, and it found something on its first run.** The phase table had gone stale
once already — it described phases 0–9 while 15 and 16 were being built on top of it — and a table
a reader trusts is worse stale than absent. `PharmacyPlanCoverageTests` fails when the table omits a
pharmacy task that has shipped.

- **The expected set is derived, never hand-kept.** A guard with a typed-in list rots exactly the way
  the thing it guards does. The ids come from `CHANGELOG.md`, which R-006 already requires every task
  to write to, and a task counts as pharmacy when its own entry names a pharmacy path. The only
  hand-maintained thing left is the table being checked.
- **It understands ranges**, so `HIS-103…132` covers thirty ids rather than one, and a second test
  asserts the range parser still resolves something — a parser that silently matches nothing is how a
  guard starts passing for free.
- **On its first run it named fifteen tasks the table had never accounted for**: HIS-052…059 and most
  of HIS-061…070. The table jumped from phase 9 to phase 15, so the pharmacy depth work before the UI
  phase and the UI phase itself were simply missing. Two rows now cover them, named by task range
  rather than by invented phase numbers.
- **What it cannot catch, said in the test itself:** it checks membership, not description — a row
  covering a range satisfies it whatever the row's prose claims. It cannot see a task that touched
  pharmacy without saying so in its entry, nor one with no entry, nor a range covering an id that was
  never built.

**The doc now has a Phase 16 section** — what HIS-103…131 delivered, grouped by what kind of work it
turned out to be, including that ten of the thirty were follow-ups this module's own log had banked,
which is why several read as corrections rather than features.

**Three corrections to the open-items list, from reading the code rather than the list:**

- **§51's 409 proof is closed** (HIS-128) — and the item is replaced by the worse thing it exposed.
  The demonstration exists; what it found is that the **client half was broken, not unfinished**:
  `AppError` has no `message` property, every page reads `error?.message`, and the server's "changed
  by someone else, reload" sentence has therefore never reached a user. Twelve write paths were
  fixed; **~114 call sites across 41 files** still show a generic fallback instead of any server
  message. That remainder is the live item now.
- **"Stock cover in days" was wrong and is removed.** The list said it needed data pharmacy does not
  own. It exists: `GetStockCoverAsync` supplies the consumption rate and HIS-125's
  `ShortageProjection.DaysUntilShortage` turns it into a per-location projection — returning
  `Unknown` rather than a large number when the rate is not known. HIS-052 had already put days of
  cover on the shortage board. The *value* half (expiry and waste in money) is still open, and still
  for the stated reason: prices.
- **Near-miss records: the claim holds, with a refinement.** Pharmacy still owns no such record type,
  but `Domain/Entities/Hr/SafetyIncidentType` exists — so whoever takes this should decide whether a
  medication error belongs in that incident model before building a second one, or the hospital ends
  up with two incident registers that disagree.

**And six gaps now visible from the code that the list did not anticipate**, each found by building
on the thing in question rather than by reading about it: free-text `AnaesthesiaEvent.Dose`; the eMAR
having no correction linkage where `LaboratoryResult` has one; a child insert not rotating its
parent's concurrency token; 23 of 87 pharmacy feature files returning a collection against 2 using
`PagedResult`; `aria-describedby` and `cdkTrapFocus` at zero across both front-end libraries; and
`InventorySeeder` being unable to run on SQLite.

Backend: new `tests/.../Common/PharmacyPlanCoverageTests.cs` (2), using the repository-root walk
`WorkflowRunnerGuardTests` already established. **No source change and no migration** — this task
ships a guard and a document.

Docs: `PHARMACY_IMPLEMENTATION_PLAN.md` — two missing table rows, a Phase 16 row and section, a note
on the numbering, and the corrected open-items list. The Phase 15 section is untouched; HIS-100 wrote
it.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release` — **0 errors**. The new guard:
**2/2**.

## HIS-131 · A day the boards can show · 2026-09-23

An empty board and a broken board look identical. Every pharmacy screen built across phases 15 and 16
renders correctly against an empty database and shows nothing at all. `PharmacyDemoSeeder` fills
them on a development install: stock on the shelf, a ward floor-stock list, a crash trolley, a queue
caught mid-shift, controlled-register movements, and a recall being worked.

**It seeds no reference data, and that is the rule the whole thing is built around.** The block's
premise — "there is no pharmacy seed" — was wrong, and the real risk was a second seeder quietly
redefining vocabularies that already have an owner. Three other seeders own them and this one looks
every value up by code:

- **`PharmacyReferenceSeeder`** — dose forms, controlled categories, reason lists.
- **`ClinicalReferenceSeeder`** — the **routes**, which are *shared clinical data on purpose*, so a
  route means the same thing to the prescriber and to the pharmacist. This one is easy to miss:
  routes are not in the pharmacy seeder, and assuming they were is what the first draft got wrong.
- **`InventorySeeder`** — item categories and units of measure, since a medication product points at
  an inventory item.

**If a vocabulary is missing, the block that needed it is skipped — never faked.** A demo seeder that
invented a second definition of a governed concept would leave that duplicate behind permanently,
long after anybody remembered the demo. Two places where that rule bites, both kept:

- With no reference data at all, the seeder writes **nothing** rather than a partial world.
- `MedicationConcept` refuses to be controlled without a category, which is right — a controlled drug
  with no schedule is not a record anyone could act on. If that vocabulary is absent the demo
  medicine is seeded **uncontrolled** rather than given an invented schedule, and the register block
  finds nothing to write.

**Two gates against Production, deliberately not the same gate twice.** `Program.cs` already had an
`IsDevelopment()` block around `InventorySeeder` for exactly this reason, and the new seeder **joined
that existing block** — no second flag, no new configuration switch. It *also* refuses `Production`
itself, case-insensitively. That is not redundancy for its own sake: a call-site `if` protects the
application's own startup and nothing else, so a test, a console tool or a future background job
calling `SeedAsync` would sail straight past it. Reference data can safely reach a live hospital,
which is why the other seeders run unconditionally. Invented patients, invented controlled-drug
movements and an invented recall cannot.

**Re-running changes nothing.** Every block finds by natural key and returns the existing row
untouched. Two tests hold that line: one asserts the counts are identical after a second pass, and
one **renames a seeded row by hand** and asserts the next run leaves the new name alone — a hospital
trying the module out should not have its edits reverted at breakfast.

Backend: new `Seed/PharmacyDemoSeeder.cs` following the existing convention exactly (same folder,
static `SeedAsync`, idempotent per row, existing rows never overwritten), plus the environment name
so the refusal belongs to the seeder; `Program.cs` calls it inside the gate that was already there.
**No entity, no configuration and no migration** — `has-pending-model-changes` reports none.

Docs: new `docs/backend/Pharmacy/DEMO-DATA.md` — what it makes, which seeder owns what, both gates
and why there are two, how to switch it off, the `DEMO-` natural keys, and how to extend it.

Tests: new `PharmacyDemoSeedTests` (7) — Production refused and nothing written on the way out,
the refusal not defeated by casing, nothing seeded when the vocabularies are absent, a believable day
once they are there, identical counts on a second pass, and a hand-renamed row surviving a re-run.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter "FullyQualifiedName~Seed"` — build 0
errors; **31/32**, the single failure the pre-existing `VisitReasonSeed_CoversEveryDepartment` (red
since HIS-029), which this filter happens to catch. The seven new tests all pass.

## HIS-130 · Telling the people who cannot see the board · 2026-09-23

The controller's pre-check said to audit before adding anything. The audit changed what this task
shipped twice, so it is worth reading before the code.

**What the audit found.** Labelling is present on both sides and did not need touching:
`his-shared` has **36 `aria-label`, 28 `role=`, 8 `tabindex`**; `his-pharmacy` has **25, 8 and 1**.
What is absent is everything to do with **announcement and focus**: `aria-live`, `aria-describedby`,
`cdkTrapFocus`, `FocusMonitor` and `LiveAnnouncer` are **zero** in `his-shared`, and the whole of
`his-pharmacy` had exactly **one** `aria-live` — the handheld scan frame's accept/reject echo. So a
pharmacist working the queue board by keyboard was told nothing when a card moved, and every inline
panel opened with focus still behind it.

**And the audit found one thing the pre-check did not: the contrast check already exists.**
`his-shared/src/lib/ui/styles/tokens.spec.ts` (HIS-070) reads `tokens.scss` directly and holds
**35 text/background pairs to WCAG AA 4.5:1 in both themes**, naming any pair that drops below. It
passes. **No second contrast spec was written, and no pair fails** — building one would have been
duplicated work dressed up as delivery.

**The primitives live in `his-shared`, because five other apps inherit the same gap.**

- `AnnouncerService` — a thin wrapper over the CDK's `LiveAnnouncer`, for an event with no home on
  screen. It **drops empty messages**: the CDK would clear the region and announce nothing, which
  reads as a working call at the call site. Politeness is a parameter because it is a judgement —
  `assertive` interrupts mid-sentence and is for a refused verification, not a routine update.
  Marking everything assertive teaches people to ignore the channel.
- `GlLiveRegionComponent` — the declarative form of the scan frame's pattern, **cited in the source
  as the thing it generalises** rather than a new house style. It is a component and not a directive
  for one reason: the region must be in the accessibility tree *before* the text lands in it, or the
  change reads as initial content and is never announced. Hiding is by CSS, never `@if` — removal
  and `display: none` both silence it.
- `GlAutofocusDirective` — moves focus onto a panel when it appears, **once**. Re-focusing on later
  change detection would yank the caret out of whatever the user moved to, which is worse than never
  focusing. `preventScroll` is on so a control below the fold does not throw away the reader's place.

**The board now says what moved.** It refreshes itself on a timer; a sighted user watches cards move
and everyone else got silence. The announcement fires **only when a stage count actually changed** and
never on the first load — a sentence on every tick is noise, and noise on this channel is the same
failure as a guard that is always red. English and Arabic.

**The ten pages, named, because "the ten main pages" cannot be verified by a reader** of an app with
thirty-five feature folders: queue board, verification (order review), dispensing (labels), doses,
dose safety (parameter policies), outpatient, pickup, controlled, compounding, patient profile.

`keyboard-access.spec.ts` guards them in the shape this repo already uses for
`design-tokens.spec.ts`, and reads what ships rather than what a test bed can construct — ten
rendered pages would mean stubbing dozens of services, and a stub that fails to construct skips the
assertion silently. It asserts: the ten files exist (so a rename cannot turn the suite into a guard
over nothing), **no positive `tabindex`**, no click handler on a plain `div`/`span` without a role
and a tab stop, **every icon-only `p-button` has an accessible name**, and decorative `pi` icons are
`aria-hidden`.

**It found one real defect on the verification page**, which is the point of writing it: the button
that removes a finding was icon-only with no name at all, and there is one per finding — a screen
reader read "button" several times over and the pharmacist had to guess which. It now names its
position.

Frontend: new `his-shared/src/lib/a11y/` (announcer, live region, autofocus, 13 specs) exported from
the public API, with `@angular/cdk` declared as the peer dependency it now is; `queue-board.page.ts`
announces stage changes; `order-review.page.ts` labels the remove-finding button; new
`keyboard-access.spec.ts` (5); `board.announce.changed` and `review.removeFinding` in English and
Arabic.

Verify: `cd frontend && npx nx run-many -t lint test build -p his-shared his-pharmacy
--configuration=production` — green: lint **0 problems**, `his-shared` **122/122** (was 109),
`his-pharmacy` **132/132** (was 127), both production builds succeeded.

## HIS-129 · Counting the round trips, and a cut the database makes · 2026-09-23

The controller cut this block to a first slice and named four steps. Three of them landed; the
fourth has an answer of "none", for a reason worth reading.

**1. The query-count harness, which nothing in the repo had.** A sweep for a `DbCommandInterceptor`
or anything named QueryCount returned zero hits in `src` and `tests` alike, so "a query-count test
caps the hottest endpoints" started by building the thing that makes it possible.

- `QueryCountInterceptor` sits on the one seam every provider goes through and counts the commands
  themselves, so a tripped bound can **print the SQL** — the difference between "expected 5, got 23"
  and knowing which twenty-three.
- **It holds no state until a test asks.** The interceptor is registered on the shared SQLite fixture
  that nearly four hundred test files use; recording every command for all of them would cost memory
  for nothing. Outside a `QueryCountScope` it is a null check.
- **Two overlapping scopes are refused, not silently split.** A nested second scope would take the
  first one's commands and both numbers would be wrong with nobody the wiser. There is a test for it.
- Registered on **both** fixtures, because the endpoint that most needed a bound does not run on
  SQLite at all (below).

**2. The follow-up HIS-072 actually left: the worklist's `Limit` now happens in SQL.** It used to
read every matching row and take the limit in memory.

- Three of the four sort keys translate on every provider. The fourth, `DetectedAt`, is a
  `DateTimeOffset`, which SQLite cannot `ORDER BY` — so the SQL order ends on `Id` instead.
- **`Id` is unique, which makes the order total and the cut repeatable.** This matters more than the
  speed: the old code fed an *unordered* result set into a stable in-memory sort, so which rows
  survived a tie at the limit boundary could differ between runs. The new version is **more**
  deterministic than the one it replaces, not less, and a test runs the same query three times and
  demands the same page.
- The page is still re-sorted in memory afterwards, purely to put `DetectedAt` back as the last
  tiebreak. That sorts at most `Limit` rows and cannot change *which* rows are in the page — only
  their order within it, which is what a pharmacist reads.

**3. Three endpoints carry a bound, and these are the measured counts — not round numbers.** A
generous bound passes while an N+1 grows underneath it, which is the one thing a bound exists to
stop. Each test also asserts the count is **unchanged** when the rows grow fifteenfold, which is the
N+1 check itself.

| Endpoint | Commands | Bound |
|---|---|---|
| Stock worklist, 30 lines | **1** | 1 |
| Queue board, 15 orders (PostgreSQL) | **3** | 3 |
| Operational dashboard, 22 orders | **9** | 9 |

**The queue board's bound is measured on PostgreSQL because it cannot run on SQLite at all** — its
`WHERE` compares `StatusChangedAt` to the start of today, and SQLite cannot translate a
`DateTimeOffset` comparison, so the handler throws before reaching the database. That is
pre-existing and unrelated to this task; `PharmacyQueueBoardReadTests` already ran on Postgres for
the same reason.

**4. Indexes: none, and that is the finding.** The block says "any index that step 3 shows is
missing, **and only those**". Step 3 measures **round trips, not query plans** — it cannot show a
missing index, and none of the three endpoints revealed one. Adding a migration on speculation would
be the opposite of what was asked, so none was added and the one plausible candidate is recorded as
a follow-up for whoever does the p95 sweep with a real `EXPLAIN`.

**On p95, since the block asks:** not measured, and deliberately not invented. These counts come from
an in-memory SQLite database and a local PostgreSQL clone on a Windows VM. They are round-trip counts,
not latencies, and nothing here should ever be quoted as one.

Backend: `PharmacyWorklistFeature` orders and cuts in SQL; new `TestDoubles/QueryCountInterceptor.cs`;
`SqliteInMemoryFixture` and `PostgresFixture` each expose a `QueryCounter`. **No entity, no
configuration and no migration** — `has-pending-model-changes` reports none, so the Migrations folder
stays at 347,946 lines across 11 files, 58% of the 600,000 budget.

Tests: new `PharmacyQueryCountTests` (4), `PharmacyQueueBoardQueryCountTests` (1, PostgreSQL) and
`PharmacyWorklistPagingTests` (4) — the three bounds, the N+1 check at each, `LIMIT` proven present
in the SQL the handler sent, the same page returned three times over rows tied on every other sort
key, the open list still in expiry order, the filters still narrowing, overlapping scopes refused,
and nothing recorded outside a scope.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~QueryCount|FullyQualifiedName~Paging"` — **11/11**, 0 skipped (the PostgreSQL case
ran rather than skipping).

## HIS-128 · Proving the write path, and a 409 nobody was showing · 2026-09-23

This block shrank twice under the controller's narrowing, and correctly: HIS-099 had already
tokenised the pharmacy model and `PharmacyConcurrencyTokenTests` answers the coverage question
permanently by reflection, while `GlobalExceptionHandler` had mapped
`DbUpdateConcurrencyException` to a 409 long before either of us. Neither is re-done here. Two
things were genuinely left, and both turned out to be real.

**1. The step nothing covered: does each _handler_ write through the tracked, tokened entity?**
A handler that read with `AsNoTracking` and re-attached, or used `ExecuteUpdate`, would pass the
reflection guard and still overwrite a colleague's edit. Twelve of the most collision-prone commands
now run twice against the same row, through the **real handlers**, and the second writer has to be
refused.

- **Interleaved, not raced — and that is the stronger test.** Two writers on two threads almost
  always serialise by luck: no conflict happens, the test passes for the wrong reason, and ten runs
  later it fails for nobody's. So the collision is *constructed*: two `DbContext` instances over one
  connection (two scoped contexts, exactly what two concurrent requests get), the second loads the
  row first and holds it at the version it read — a pharmacist with the screen already open — then
  the first commits, and only then does the second write. EF hands the second handler the instance it
  is already tracking, stale token and all. The production race, every time, with no scheduler
  involved.
- **The result worth reading:** most pharmacy commands are stopped by their aggregate's own state
  machine before the token is ever consulted — a second "close" or "verify" is refused because the
  record has moved on. The token is what protects the **repeatable** commands, the ones a second
  pharmacist may legitimately run: counting a case line, routing an order. Each test records which
  of the two guards fired, and every one asserts the invariant that matters: the second writer never
  silently succeeds.
- **The gap the token cannot close, pinned rather than papered over.** `IssueToCase` and
  `AddDestructionLine` *add a child row*, which does not mark the parent modified, so the parent's
  `RowVersion` never rotates and there is nothing to compare. For two runners adding two different
  lines that is correct. For a writer adding a line to a parent somebody else has just moved on, only
  the aggregate's own status check stands there — and it is reading the state that writer loaded. A
  test now asserts today's behaviour so that changing it is a deliberate act with a failing test
  attached; closing it means making a child insert touch its parent, which is a design change and was
  not this task's to make.

**2. The client half was not merely unfinished — it was broken, and it hid a second bug.**
`errorInterceptor` normalises every failure into an `AppError`, which carries `status`, `title` and
`detail` and **no `message`**. Every page in this app reads `error?.message`, so that is always
`undefined` and the page falls back to its own generic text. The server has been sending *"This
record was changed by someone else since you loaded it. Reload and try again."* the whole time and
**no user has ever seen it** — they saw "could not save" and pressed the button again, which is
precisely the wrong thing to do with a conflict.

- New `shared/write-conflict.ts` turns a 409 into a reload instruction, **translated**, because the
  server writes that sentence in English only. Adopted at the write paths of the twelve commands the
  new tests cover: the theatre count-back, the controlled register, the kits, the order review.
- Deliberately narrow: it changes the 409 and nothing else. Surfacing `AppError.detail` for every
  other failure would put English server text into an Arabic UI across the whole app — a separate
  problem, recorded as a follow-up with its count.
- **The second bug it exposed:** the order review's stale-parameter branch read
  `error.error.title` — the raw `HttpErrorResponse` shape, which never reaches a page. Its own spec
  hand-built that same shape, so spec and page agreed with each other and both disagreed with the
  server: the branch could not fire in production. Both are now on the `AppError` shape.

Backend: new `tests/.../PharmacyWriteConcurrencyTests.cs` (12); `PharmacyTestData` gains context-level
overloads so a test can build several contexts over one connection. **No source change, no new
entity, no migration** — the twelve handlers all passed.

Frontend: new `shared/write-conflict.ts` and its spec; write paths updated in `case-supply.page.ts`,
`controlled.page.ts`, `kits.page.ts` and `order-review.page.ts`; `common.changedBySomeoneElse` in
English and Arabic.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter "FullyQualifiedName~Concurrency"` —
**18/18** (6 before this task). `npx nx run-many -t lint test build -p his-pharmacy` green, 127 specs.

## HIS-127 · Where every figure came from, and what changed since admission · 2026-09-23

**The rule this task had to get right, and the one the next reader will need:** `MedicationAdministration`
never rewrites a recorded outcome — its own guard throws once a row has one — so **a correction is a
new row**, and a dose that was held and then given exists twice. Anything that counts eMAR rows
counts that dose twice.

- **How a correction is identified, and the honest limitation.** Unlike `LaboratoryResult`, which
  carries an explicit `CorrectsResultId`, the eMAR row has **no linkage column at all**. So the
  correction cannot be followed by a pointer; it is identified by the administration event the rows
  are both about — the slot `(MedicationOrderId, ScheduledAt)`. Nothing in the schema enforces that
  pair as unique, which is exactly how the second row is representable. Within a slot the **latest
  row that carries an outcome** wins, ordered by when it was **written** and never by
  `AdministeredAt`, because a correction usually back-dates the administration time and ordering by
  it would pick the wrong row precisely when it matters. The rule lives in one place,
  `AdministrationCorrections`, with its reasoning, so the next feature copies it instead of
  inventing a second one.
- **The trade this makes, stated rather than hidden.** Two genuinely separate doses booked on one
  order at the identical instant would collapse into one. A schedule does not produce that;
  corrections are routine; and over-counting doses in a medication profile is the dangerous
  direction of the two errors.
- **Doses are shown beside chart rows.** `1 dose given, from 2 chart rows` — so the difference a
  correction makes is visible instead of being quietly absorbed. A row count is never presented as a
  dose count.
- **Every figure says where it came from, who recorded it and how old it is.** One `Provenance`
  shape across home medications, current medications, allergies, laboratory results and
  administrations. An age of `null` means **no date was recorded**, which is a different statement
  from "it is new" and reads as one.
- **Unverified is shown as unverified, not hidden and not promoted.** An allergy nobody confirmed and
  a laboratory result the lab has not verified are both displayed and both flagged.
- **What nobody recorded is named.** Empty sections carry a gap instead of reading as reassurance —
  and "no allergy has ever been recorded" is spelled out as **not** the same as "no known allergies".
- **The admission delta reports two different things and never conflates them:** what the chart shows
  (derived from the orders) and what somebody decided (the reconciliation row). Where they disagree
  — continued at admission with no active order, stopped at admission with one still running — that
  is surfaced as a **discrepancy** and sorted first, rather than resolved by preferring one, because
  which of the two is wrong is a clinical question a query cannot answer.
- **A reconciliation is create-only, so a later decision amends an earlier one.** The latest decision
  per order wins — the same collapse as the eMAR — and the row says it was amended, so the earlier
  decision is not silently swallowed.
- **A home medicine with no decision is `NotReconciled` even when a matching order exists**, because
  the order might be a coincidence and §43 wants the decision recorded.
- **Dose, route and frequency are compared, never parsed.** "5 mg" and "5mg" are reported as a
  change: that is a pharmacist reading two strings that differ, rather than a parser deciding they
  are the same dose and being wrong about a decimal point.
- **Both new reads go through the same break-glass gate as the profile** (§47; HIS-099), with a test
  that says so — a second read path into one chart must not be a way around the first one's gate.

Backend: new `Features/Pharmacy/PatientProfile/MedicationProfileCompletenessFeature.cs`
(`AdministrationCorrections`, `ProvenanceDto`, `GetMedicationProfileCompletenessQuery`,
`GetMedicationChangesSinceAdmissionQuery`); two endpoints on `PatientMedicationProfileController`.
**No new entity, no new permission and no migration** — every figure reads what is already recorded,
and `has-pending-model-changes` reports none.

Frontend: the patient profile page gains the admission delta (discrepancies first, the decision and
who made it, amendments marked) and the completeness panel (gaps, home medications, allergies, labs
and administrations, each line ending in its source, its recorder and its age; a corrected
administration shows what was recorded before). Both read beside the profile and fail soft, so a user
without the permission still sees the chart. English and Arabic.

Tests: new `MedicationProfileCorrectionRuleTests` (5, no database — the collapse rule on its own),
`MedicationProfileCompletenessTests` (7) and `MedicationProfileChangesSinceAdmissionTests` (6): a held
dose later given is one dose and not two, a back-dated correction still wins, a correction raised but
not yet recorded does not blank the outcome already on the chart, two slots stay two doses, the same
slot on different orders is not a correction, every section carries its source and age, an
unconfirmed allergy is shown and flagged, a corrected laboratory result replaces the one it
superseded, the gaps are named, break-glass is required, and on the delta: the four classifications,
the unreconciled gap, both discrepancy directions, and a later decision amending an earlier one.
Five more frontend specs.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~PatientMedication|FullyQualifiedName~Profile"` — **25/25** (7 before this task).
`npx nx run-many -t lint test build -p his-pharmacy` green, 123 specs.

## HIS-126 · What the theatre was given, and what came back · 2026-09-23

**The load-bearing decision, and the one a later reader is most likely to undo:** the case supply
record keeps its **own counted quantities**, deliberately duplicating what the anaesthetic chart
already records — because `AnaesthesiaEvent.Dose` is a **string**, so it cannot be summed, and a
variance report built by parsing free text would be confidently wrong in a record that ends in a
controlled-drug register. The chart stays the clinical narrative and is never written from here.

- **Where the two can be compared without arithmetic, they are.** A `MedicationGiven` event for a
  medicine with no issued line is surfaced: a **presence check**, not a sum. It catches the real and
  common case — something was given that the pharmacy never sent, so it came from somewhere nobody
  has accounted for. The dose on that event is shown as written and never parsed.
- **Linked to the EMR's `SurgeryCase`.** No pharmacy-side case entity: the theatre list already has
  one, and two would disagree about when a case started.
- **The four quantities are counted, never derived.** Issued, used, wasted, returned — and the
  variance is what is left over. Inferring any one from the others would make the variance always
  zero, which is the single thing this record must never do.
- **A negative variance is still a discrepancy.** A theatre returning more than it was given is as
  much a question as one returning less, so it is reported rather than clamped.
- **Close is refused while any variance is unexplained.** A case that closes with medicine
  unaccounted for is exactly what §14 exists to prevent, and for a controlled line it is what the
  register exists to prevent.
- **A second trip for the same product is more of the same line, not a second line.** The count at
  the end is per product; two lines would make the anaesthetist count the same vial twice.
- **The controlled half reuses HIS-090 rather than inventing a third attestation.** The anaesthetist
  counts, a second person witnesses, they can never be the same person, and at close the used and
  wasted quantities become a `ControlledDrugRegisterEntry`. What came back is not a register
  movement here — it re-enters by the ordinary return path.
- **Whether a medicine is controlled is copied onto the line at issue**, because that is what governs
  this record: a concept reclassified next year must not change how last year's case was counted.

Backend: new `Domain/Entities/Pharmacy/CaseSupply.cs` (`CaseSupply`, `CaseSupplyLine`,
`CaseSupplyStatus`); new `Features/Pharmacy/CaseSupply/CaseSupplyFeature.cs` (open, issue, account,
reconcile, close, and the read with the given-but-not-issued check); new
`Configurations/Pharmacy/CaseSupplyConfiguration.cs`; new `PharmacyCaseSupplyController`; three
seeded permissions. Migration `AddCaseSupply` — Migrations folder **295,559 lines across 9 files →
347,946 across 11**, 58% of the 600,000 budget.

Frontend: new handheld `case-supply.page.ts` — one line at a time with thumb-sized number pads, the
variance shown the moment it appears with its reason required, the witness named where a controlled
medicine was carried, and the chart's unissued medicines warned about at the top. English and Arabic.

Tests: new `CaseSupplyRuleTests` (9) and `CaseSupplyTests` (7) — the variance arithmetic with
nothing inferred, a negative variance, the second trip merging, two signatures that must differ, no
witness needed without a controlled line, close refused then allowed, close before counting refused,
nothing to explain on a balanced line, a closed record refusing both issue and cancel, the register
entry carrying the count and the witness, an uncontrolled case writing nothing to the register, the
witness requirement through the handler, the presence check firing and not firing, and one live
supply record per case.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~CaseSupply|FullyQualifiedName~Controlled"` — **66/66 on the first run** (50
before this task). `npx nx run-many -t lint test build -p his-pharmacy` green.

## HIS-125 · What will bite, and when · 2026-09-23

- **A projection, not a second shortage record.** `MedicationShortage`'s own summary says it is "a
  governance record, **not a stock reading**" — it holds the fact that a supplier has stopped
  shipping, which Inventory cannot know. A projected time-to-shortage *is* a stock reading, so it
  lives in a query and the declared shortage stays a governance row. The board shows both, side by
  side, and the projection reports `HasDeclaredShortage` without letting it change the arithmetic.
- **Its own grading, because `ShortageSeverity` exists twice with different ordinals.** Pharmacy's
  `Critical = 2`; the Inventory report DTO's `Critical = 0`. The same word serialises to a different
  number depending on which one a caller binds. `ShortageProjectionGrade` shares no member name with
  either, **and a test asserts both the ordinal collision and the absence of overlap** — so nobody
  later "simplifies" the projection onto one of them.
- **Two double-counts, not one.** The block warned about reservations and was right: a hard hold has
  **already** moved stock out of Available, so counting the same order's requested quantity as
  demand subtracts it twice. But **"ordered" is not "coming"** either — a purchase-order line
  received in full is already on the shelf. Open inbound is **ordered minus received**, floored at
  zero, read from `PurchaseOrderLine.ReceivedQuantity` rather than by re-summing goods-receipt
  lines, which would drift the first time a receipt was voided.
- **Only an approved, sent or partly-received order counts as supply.** An order nobody has approved
  is a wish, and telling a pharmacist they are covered by stock that was never ordered is how a
  board earns being ignored.
- **"Nothing issued recently" is `Unknown`, not `Covered`.** An item nobody has used might be dead
  stock or might be one nobody has needed yet, and "covered" promises a supply nobody has measured.
  `DaysUntilShortage` returns **null** rather than a large number standing in for "never", because a
  sort by time-to-shortage would otherwise bury a real risk under an item nobody has touched —
  `Unknown` sorts last for the same reason.
- **The consumption rate is Inventory's, through the gateway.** `AverageDailyConsumption` is already
  measured from the ledger and already read by the pharmacy board; a second calculation here would
  eventually disagree with the replenishment page about the same item.
- **Projected supply is not floored at zero.** A board that clamps cannot tell "just enough" from
  "short by two hundred".

Backend: new `Features/Pharmacy/Shortages/ShortageProjectionFeature.cs` (`ShortageProjectionGrade`,
`ShortageProjection`, `ProjectedShortageQuery`); one endpoint on `ShortagesAndRecallsController`.
No migration and no change to `MedicationShortage` — every figure reads what is already recorded.

Tests: new `ShortageProjectionMathTests` (7, pure) and `ShortageProjectionQueryTests` (6, against
**real Postgres**) — open inbound as ordered-minus-received including an over-receipt, the statuses
that count, supply arithmetic, the null-not-covered rule, the grade boundaries, the
`ShortageSeverity` collision, and on the database: an order that already holds a reservation counted
once rather than twice, one without a reservation counted as demand, a **partial receipt** counting
only the remainder, a draft order counting as nothing, `Unknown` for an unmeasured item, and a
declared shortage shown beside the projection without changing it.

The query tests are `[RequiresPostgresFact]` because the projection reads Inventory's
`GetStockCoverAsync`, which does not translate on SQLite — the same reason Inventory's own
`StockCoverQueryTests` are.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Shortage|FullyQualifiedName~Projection"` — **53/53** (40 before this task).

## HIS-124 · The stock that was destroyed actually leaves the ledger · 2026-09-23

- **The disposal leg the gateway never had.** `IInventoryStockGateway` had Issue, Return,
  ReverseIssue, Reserve, Quarantine and Transfer — and no way to write stock off. `DisposeAsync`
  creates, approves and disposes an Inventory `DisposalRequest` in one call, the same shape
  `CreateStockTransferAsync` uses and for the same stated reason: **the approval it stands for has
  already happened** on the caller's side. Inventory still owns the ledger and keeps its own record,
  so a write-off raised from Pharmacy and one raised from the store look identical in its reports.
- **The amendment expected the Inventory side to need building too. It did not.**
  `DisposalRequest`, `RecordDisposalCommand` and `InventoryTransactionType.DisposalOut` all already
  existed and were correct — **only the port was missing**. Nothing in Inventory was changed.
- **HIS-090 is retrofitted, and the gap it closes is a real one.** Confirming a controlled
  destruction now posts a `DisposalOut` out of Quarantine. Until now **the register entry was the
  only record that the quantity was gone**: Inventory carried the drug as quarantined stock for
  ever, so the ledger and the controlled register disagreed permanently about a controlled drug.
- **Idempotent on a stable per-line key, checked before anything is written.** A disposal has no
  reversing entry, so a retry that posted a second one would destroy stock nobody destroyed.
- **Destroying more than is there is refused, not clamped.** A quarantine hold takes what it can
  find; a write-off must not, because clamping would leave the certificate and the ledger
  disagreeing about what was burned.
- **A batch, not a row per item**, because that is how destruction happens: a trolley is burned in
  one visit by one person with one witness. **The reason is per line** — one trolley holds expired
  stock, damaged stock and a fridge failure's worth of vaccine, and a report calling them all
  "expired" is one nobody can act on.
- **The witness rule is policy, not ceremony.** Always for a high-alert or hazardous medicine, and
  above a value threshold for anything else — a rule that makes a pharmacist find a colleague for
  four expired paracetamol is one people work around, and a witness rule people work around protects
  nothing. Where a witness is required it can never be the person authorising.
- **Controlled stock is refused in this chain**, because HIS-090's records a collection witness, a
  destruction store and a register entry; letting it through here would give it a second, weaker
  path.
- **Certificates are attachments now, on both chains**, and **the old strings stay readable beside
  the new field**. For a destruction recorded before HIS-092 existed, that string is the only
  evidence it has; migrating it away to a placeholder row would have been tidier and worse.
- **Waste certificates get their own classification.** `DestructionCertificate` maps to
  `pharmacy:controlled:read`/`:destroy`; requiring controlled-drug rights to file the certificate
  for four boxes of expired paracetamol would either block ordinary work or push controlled-drug
  access at people who do not need it. The classification is what decides who may see a document,
  so two documents with different audiences are two classifications.

**An existing test caught a real error in the new gateway.**
`ControlledCustodyTests.TheDestructionChain_RunsShelfToCertificate_AndTakesTwoDifferentWitnesses`
failed because `DisposeAsync` passed the witness as the disposer as well, collapsing Inventory's own
"a witness is someone other than the person disposing" rule into one field. The request now carries
both people separately.

Backend: new `Domain/Entities/Pharmacy/DestructionBatch.cs` (`DestructionBatch`,
`DestructionBatchLine`, `DestructionBatchStatus`); new
`Features/Pharmacy/Destruction/DestructionBatchFeature.cs` (`DestructionWitnessPolicy`, open/add
line/authorise/destroy/attach-certificate, the batch list and the waste report); new
`Configurations/Pharmacy/DestructionBatchConfiguration.cs`; new `PharmacyDestructionController`;
`IInventoryStockGateway.DisposeAsync` with `StockDisposalRequest`/`StockDisposalHandle`;
`ControlledDestruction.CertificateAttachmentId` + `AttachCertificate`, and its destroy handler now
posting the write-off; `PharmacyAttachmentClassification.WasteDestructionCertificate`; three seeded
permissions. Migration `AddDestructionBatches` — Migrations folder **243,436 lines across 7 files
→ 295,559 across 9**, 49% of the 600,000 budget.

Tests: new `DestructionWitnessRuleTests` (7) and `DestructionBatchTests` (6) — the witness rules,
the batch arithmetic with a reason per line, a batch that cannot be destroyed until every line's
disposal is posted, the stable source key, the stock actually leaving the ledger with Inventory's
own `DisposalRequest` marked Disposed, a second destroy posting nothing, controlled stock refused,
over-quantity refused rather than clamped, and the waste report grouped by reason with the
controlled half counted beside it.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Destruction|FullyQualifiedName~Waste"` — **22/22** (9 before this task).

## HIS-123 · Which loud rules are earning it · 2026-09-23

**The pre-check identified the one way this feature could do harm, and the whole design is built
around it: a rule with no data is not a rule nobody minds.** Eight of the twelve `CdsRuleKind`
values — Renal, Age, Pregnancy, Route, Monitoring, Formulary, Controlled, LookAlike — have no
`ClinicalAlertType` at all. Built naively, the first thing this feature would recommend is demoting
the renal, pregnancy, controlled and look-alike checks, on no evidence, because none can exist.

- **"No data" is a distinct state from a measured 0%, everywhere.** `OverrideRate` is **null** for a
  rule that never fired, never zero; every kind gets a row so an absent one cannot read as "fine";
  and the explanation distinguishes "nothing fired this period" from "nothing can ever fire".
- **A demotion proposal is impossible without evidence, and the rule lives in two places.**
  `AlertFatigueRules.ShouldProposeDemotion` returns false for zero fires under *any* threshold, and
  `CdsDemotionProposal.Raise` throws — so it cannot be reached around the handler. Both are tested.
- **A high rate on too few fires is not evidence either.** Two overrides out of two is 100% and means
  nothing; there is a minimum-volume floor beside the rate threshold.

**The pre-check was half right about where the numbers come from, and the correction matters.** It
says the raw material "is not in Pharmacy" and to read `ClinicalAlert`. For the **coded override
reasons** that is exactly right and this reads them, with no second pharmacy-side override record.
But **fire counts and override counts are already pharmacy-side**: HIS-087's
`VerificationRuleEvaluation` records every rule that judged a signature, with `WasOverridden`, the
`CdsRuleId` and `CdsRuleVersion` in force. That source is better for this purpose and is the one
used, because it covers **all twelve kinds** rather than the four with an alert stream, and it is
already attributed to the rule version. The alert join supplies the reason mix only, and only where
a stream exists.

- **The `CdsRuleKind` → `ClinicalAlertType` map is written down in one place**, with the eight
  unmapped kinds named as a set rather than left to be inferred from a missing dictionary entry. A
  test asserts every kind is *either* mapped *or* named — so a thirteenth kind nobody classified
  fails immediately.
- **Severity is the pharmacy's four-value `VerificationIssueSeverity`, and the DTO says so.** The
  EMR's `ClinicalAlertSeverity` has three values graded differently; this report groups by the scale
  the rule is actually configured in, because that is the scale a demotion changes.
- **Evidence is frozen onto the proposal at the version it was measured against.** Counts move with
  every verification, so a proposal pointing at a live query would change its own justification while
  a committee read it — and a verification from last month has to stay explicable against last
  month's rule.
- **A demotion is a governed change, not a setting somebody turns down.** Accepting carries it out
  through the ordinary `SaveCdsRuleCommand` path, so the rule gains a new version like any other,
  and the proposal records which version resulted. A decision needs a reason either way, and a
  decided proposal cannot be decided twice.
- **A proposal must make the rule quieter or it is refused.** Raising severity is a different
  decision with a different burden of proof, and letting it through here would launder it as
  alert-fatigue work.

- **The report is facility-scoped, and a standing guard is what said so.** `AlertFatigueReportQuery`
  ends in `ReportQuery` and carries a `Guid? FacilityId`, so `FacilityScopeCoverageTests` failed until
  it implemented `IPharmacyFacilityScopedQuery` with a **settable** property — `FacilityScopeBehavior`
  corrects it in place before the handler sees it, so a caller cannot read another site by asking for
  it. Override rates are governance evidence about how one site’s pharmacists work; cross-site
  reading takes `pharmacy:orders:cross-facility:read`.

Backend: new `Domain/Entities/Pharmacy/CdsDemotionProposal.cs`; new
`Features/Pharmacy/Cds/AlertFatigueFeature.cs` (`CdsAlertTypeMap`, `AlertFatigueRules`,
`AlertFatigueReportQuery`, `ProposeCdsDemotionCommand`, `DecideCdsDemotionCommand`,
`CdsDemotionProposalsQuery`); new `Configurations/Pharmacy/CdsDemotionProposalConfiguration.cs` with
one open proposal per kind; four endpoints on `PharmacyCdsController`. Migration
`AddCdsDemotionProposals`.

Tests: new `CdsAlertFatigueRuleTests` (6), `CdsDemotionProposalTests` (6) and
`AlertFatigueReportTests` (3) — the null-not-zero rate, a demotion never proposed without data under
any threshold, a high rate on too few fires, the inclusive threshold, the eight unmapped kinds named
and every kind classified, the quieter-or-refused rule, the frozen evidence with its rule version,
a decision needing a reason and refusing to be made twice, an acceptance naming the version it
produced, and the rollup on an empty database reporting twelve "no data" rows and zero candidates.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Cds|FullyQualifiedName~AlertFatigue"` — **23/23** (8 before this task).

## HIS-122 · Turnaround at the tail, and the journey a patient actually waits · 2026-09-23

**The amendment asked which of its five items were already done. Answer: none of them — only the
base reports existed.** `GetTurnaroundReportQuery` and `WorkloadRowDto` are real, exactly as the
amendment says, and both are left in place; p90/p99, the outpatient journey, the staff and location
filters, the localised export and the percentile tests were all missing.

- **p90 and p99 sit beside the mean and the median, not instead of them.** Three numbers answering
  three questions: the mean moves when any value moves, the median says what a typical order did,
  and the tail is what actually breaks a turnaround target. HIS-100's report keeps its mean and
  median untouched, and a test asserts the new p50 equals its median for the same orders.
- **Nearest-rank percentiles, deliberately.** The answer is always a value somebody actually waited.
  Interpolating between two orders produces a number no order experienced, and a manager reading
  "p90 = 47.5 minutes" is entitled to assume some order took about 47.5 minutes.
- **An empty sample is null, never zero.** "Nothing happened" and "everything was instant" are
  opposite facts, and a chart cannot tell them apart once both are 0.
- **Every step carries the volume behind it.** A p99 over four orders is a different claim from a
  p99 over four thousand, and the percentile cannot be read safely without the count.
- **The outpatient journey is its own report**, not a column on the order turnaround: received,
  filled, collected. Three steps rather than one total, because the remedies differ — a slow fill is
  a pharmacy problem and a slow collection is a patient who has not come to the counter, and one
  combined number hides which is happening. **The collection step is the part a patient experiences
  and no order-level figure measures it at all.**
- **The clock starts where the pharmacy's knowledge starts, and the doc says so.**
  `OutpatientPrescription` keeps `ValidFrom` as a **date** and has no prescribed-at instant, so a
  minutes-level "written to filled" is not measurable. The order's `ReceivedAt` is a real business
  instant and is the earliest honest anchor; using the row's audit `CreatedAt` would look like an
  answer and be an artefact of when a record happened to be saved — the same mistake HIS-121 caught
  in its recall window.
- **An intervention has no location, so a location-scoped workload drops it rather than guessing.** A
  count that silently means "everywhere" inside a report the reader has scoped to one pharmacy is
  worse than an absent one.
- **Pharmacy CSV exports have Arabic headers for the first time.** HIS-051's export machinery has
  existed since then, but **only Inventory had column maps** — a pharmacy list asked for as CSV came
  back with whatever the serializer chose. The new maps are reflected from the row DTO, so the
  file's columns are the page's columns in the page's order, and the guard fails if a new column has
  no label. Adding them immediately surfaced nineteen unlabelled columns, which is the guard working.

Backend: new `Features/Pharmacy/Analytics/TurnaroundPercentilesFeature.cs` (`PercentileMath`,
`TurnaroundStepDto`, `GetTurnaroundPercentilesQuery`, `GetOutpatientTurnaroundQuery`,
`TurnaroundSteps`); new `Features/Pharmacy/Exports/PharmacyExportMaps.cs` registered in DI;
nineteen new labels in `ExportLabels`; `GetWorkloadReportQuery` gains `PharmacyLocationId` and
`UserId`; two endpoints on `PharmacyAnalyticsController` and two filters on its workload endpoint.
No migration — every figure reads what is already recorded.

Tests: new `TurnaroundPercentileMathTests` (6, known inputs worked out by hand) and
`TurnaroundAndWorkloadExportMapTests` (2), plus six in `PharmacyAnalyticsTests` for the percentile
report agreeing with the report beside it, an empty period reporting no steps rather than zeroes,
the pharmacist and location filters, a backwards period refused, and the workload filters.
**The test names were chosen to fall inside this task's own Verify filter** — the first draft did
not, so the acceptance gate ran five fewer tests than it appeared to.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Turnaround|FullyQualifiedName~Workload"` — **19/19** (5 before this task).

## HIS-121 · Consumption, cut the other four ways · 2026-09-23

- **HIS-100's consumption report is untouched.** It already answers §46.3 per medication concept,
  with returned and wasted reported beside dispensed rather than folded into it, and the amendment
  was right to say so. What was missing is the rest of the section.
- **One reader behind every figure, and a test that proves it.** Each new cut goes through
  `ConsumptionReader`, so a figure and its drill-through cannot disagree — and
  `GroupedByMedication_IsTheSameArithmeticAsTheReportHis100AlreadyServes` asserts row for row that
  the new per-medication grouping equals the existing report. Five independently written sums that
  each decide for themselves what "dispensed in June" means is exactly how a total stops matching
  the report next to it.
- **Four cuts: medication, product, location, department.** Department comes from the encounter's
  `DepartmentItemId` — the reference id, never the legacy free-text field beside it, because a
  report grouped on typed names cannot be totalled.
- **A dispense with no department gets its own row rather than vanishing.** "Unattributed" is an
  awkward row; a report whose rows do not add up to its own total is worse.
- **Movers are ranked once and read from both ends**, and only medicines that actually moved are
  ranked. A medicine nobody dispensed is an absence, not a slow mover, and filling the slow list
  with the catalogue's untouched half buries the ones that moved a little — which are the
  interesting case. The slow end keeps its rank in the full ordering, so a reader sees "48 of 50"
  rather than "1st slowest", which reads like the opposite of what it is.
- **The drill uses the same reader and the same key function as the figure**, so "the rows behind
  this number" is true by construction rather than by a second query somebody has to keep in step.

**Two things §46.3 asks for that this repo cannot honestly answer, both reported rather than faked:**

- **Stock-out frequency is not computable.** `PharmacyStockWorklistItem` keeps one row per location,
  item and kind, and `Evaluate` reopens a resolved row by **overwriting** `DetectedAt` — so an item
  that stocked out five times is indistinguishable from one that stocked out once. The ledger cannot
  supply it either: `InventoryTransaction` stores the movement, not the balance after it, so
  counting crossings to zero means replaying every transaction for every item rather than running
  one grouped query. Shipped instead: **what is out now and how long each has been out**, with the
  limitation stated in the DTO's own doc and on the screen. A "frequency" derived from one surviving
  detection time would be a number that looks like an answer and is not one.
- **There is no service line in this system.** No entity, no catalog, no field — the nearest thing is
  the `specialty` catalog, and a specialty is not a service line. Inventing one is reference-data
  design, not a query, so it is named as a gap rather than guessed at.

- **Recall exposure is windowed on the recall's announcement date, not the follow-up row's
  `CreatedAt`.** The first version used the audit stamp and a test caught it: that is infrastructure,
  and a backfilled or regenerated follow-up would have moved a recall into a different month.

Backend: new `Features/Pharmacy/Analytics/ConsumptionAnalyticsFeature.cs` — `ConsumptionDimension`,
`ConsumptionReader`, `GetConsumptionByDimensionQuery`, `GetMedicationMoversQuery`,
`GetConsumptionDrillQuery`, `GetStockOutExposureQuery`, `GetRecallExposureQuery`; five endpoints on
`PharmacyAnalyticsController`. No migration — every figure reads what is already recorded.

Frontend: the analytics page gains the grouped table with a dimension picker and a per-row drill
dialog, the ranked movers, the stock-out list with its limitation written on it, and recall
exposure by how the lot left. English and Arabic.

Tests: new `ConsumptionAnalyticsShapeTests` — eleven, one per figure as the task asks, plus the
agreement test above: the product cut splitting what the medication cut combines and both totalling
the same, location and department reading structured ids, the unattributed row adding up, the window
excluding May on every cut, a backwards period refused rather than quietly empty, movers ranking
only what moved, the drill totalling to its figure, an empty drill being an answer rather than an
error, stock-outs reporting only what is open, and recall exposure keeping retrieved apart from
outstanding.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Consumption|FullyQualifiedName~ReportQueryShape"` — **73/73** (62 before this
task). `npx nx run-many -t lint test build -p his-pharmacy` green.

## HIS-120 · The first dose nobody is waiting for any more · 2026-09-22

- **The whole task is about silence, and that is why it is a sweep.** HIS-094 reconciles doses the
  ward said something about — its inbox is driven by `MedicationAdministrationRecordedDomainEvent`,
  which only fires from `RecordGiven`/`RecordNotGiven`. **A first dose that is verified, dispensed
  and then simply never given raises no event at all**, so reconciliation is structurally blind to
  it. Nothing woken by an event can catch that; the only way is to go and look, so the work is an
  idempotent command run on a five-minute timer.
- **The clock starts at verification**, in the same transaction as the pharmacist's signature — so
  an order cannot be verified without the clock starting — and stops when the eMAR records the dose
  given. `FirstDoseTracking` is a pharmacy-side row: **pharmacy does not write the MAR**, it reads
  it, which three existing class docs say outright.
- **The SLA is per priority and a whole journey**, verification to administration, not one board
  stage. It reuses the queue board's convention that **a priority with no figure is never late**
  rather than instantly late — a number a hospital has not set must not silently become zero and
  paint every order red.
- **Escalate exactly once, and the guard is on the row.** `Breach` and `Escalate` each return true
  only on the transition, so a second sweep — or a second process running one — cannot tell anybody
  again. An escalation that repeats every five minutes is one people learn to ignore, which is worse
  than none.
- **The escalation says whose problem it is.** `IsPharmacySide` distinguishes an order still
  undispensed from one sitting on the ward untouched. "Late" without "whose" produces a list both
  sides assume is the other's.
- **Two closures that are decisions, not gaps.** A discontinued, cancelled or rejected order closes
  the row **without a breach** — nobody is waiting for it — and so does a coded not-given outcome,
  because at that point the ward has spoken and HIS-094 owns what happens to the medicine. Counting
  either as late is how a worklist becomes something people close without reading.
- **The missed-dose worklist is deliberately not HIS-094's list.** That one is doses the ward
  recorded an outcome for; this one is scheduled doses nobody has touched. Different remedies, so
  merging them would hide the one that needs chasing behind the one that needs accounting. Both
  respect the same round window: a dose is not late the minute its time passes.
- **No roster was invented.** The escalation is an `AlertCatalog` entry routed by the existing
  role-based alert rules, exactly as the task's pre-check requires. HIS-091 hit the same wall for
  STAT orders and shipped the lane with no notification; the difference here is that a role-based
  recipient set already exists to send to.

Backend: new `Domain/Entities/Pharmacy/FirstDoseTracking.cs` (`FirstDoseTracking`,
`FirstDoseStage`, `FirstDoseRules`); new `FirstDoseOverdueDomainEvent`; new
`Features/Pharmacy/Doses/FirstDoseFeature.cs` (the two worklists, `SweepFirstDosesCommand`,
`FirstDoseClock`); `FirstDoseSlaOptions` on `PharmacyOptions` beside the queue board's;
`FirstDoseClock.StartAsync` called from `VerificationFeature`; new
`FirstDoseTrackingConfiguration`; new `Services/FirstDoseSweepHostedService.cs`; two endpoints on
`PharmacyDosesController`; `PharmacyEventTypes.FirstDoseOverdue` with its outbox handler, envelope
and `AlertCatalog` entry. Migration `AddFirstDoseTracking`.

Tests: new `FirstDoseRulesTests` (6, pure) and `FirstDoseTests` (10) — the clock not restarting on
re-verification, an outpatient order not starting one at all, a STAT breach escalating once and
staying once, a routine order not being late at the hour a STAT one is, administration closing the
row, a discontinued order and a ward refusal both closing it without a breach, the worklist naming
the stage and who is holding it up, a silent scheduled dose reaching the missed list, and both a
dose inside its round and one the ward answered staying off it.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~FirstDose|FullyQualifiedName~DoseDisposition"` — **22/22 on the first run**
(10 before this task).

## HIS-141 · Baseline3: the migration history is one file again · 2026-09-22

- **688,287 lines across 25 files → 140,571 across 3.** Phase 16's eleven migrations took the folder
  past HIS-135's 600,000-line budget, which exists because 188 Designer files once put Roslyn over
  3 GB and the production box OOM-killed `csc` on every deploy. `Baseline3` retires
  `Baseline2` and the eleven after it.
- **This is what the guard working looks like.** HIS-118's whole-suite run caught the breach the day
  it happened and the squash followed one task later. The previous one (HIS-134) followed its breach
  by **thirty** tasks, because every task in between verified with a narrow `--filter` that never
  touched `MigrationBaselineTests`. Same guard, same recipe; the difference is entirely the
  standing rule that a task's evidence is the whole run.
- **The six GIN indexes were carried by hand again.** A baseline is generated **from the model**, so
  the `pg_trgm` expression indexes created by raw SQL in HIS-071 are not in it and every squash
  drops them silently — nothing fails, the medication picker's `lower(name) LIKE '%term%'` just
  becomes a sequential scan of the whole catalogue. They are hand-added to `Baseline3.Up()`/`Down()`
  with the reason, and `FreshDatabase_FromTheBaseline_HasTheSchema_TheLegacyMigrationsProduce` is
  what would have caught the omission, as it did in HIS-134.
- **The other raw SQL was checked and deliberately not carried.** Three of the eleven retired
  migrations run `migrationBuilder.Sql`, and all three are **data backfills** — a database built
  from `Baseline3` has no rows for them to fix. Carrying them would have been wrong, not merely
  unnecessary.
- **The deploy chain is six scripts, not five.** The task block said five, quoting my own arithmetic
  from the HIS-118 escalation; it was wrong. **Each link costs two files**, an idempotent script and
  an adopt script, so a third link takes the chain from four to six. `deploy.yml` names every script
  literally in two places — the `scp` source list and the `apply` calls — and both are updated,
  which is the failure HIS-134's mid-task note warned about.
- **The standing ordering trap holds at every link**: `adopt-baseline-N.sql` runs **before**
  `migrate-baseline-N-idempotent.sql`, because that script's first section is baseline N's own
  `CREATE TABLE`s guarded on baseline N being absent from the history.
- **The budget is untouched.** HIS-135 derived 600,000 from the compile ceiling with evidence; a
  squash that lands at 140,571 is a reason to leave it alone, not to raise it. That leaves roughly
  **nine migrations** of headroom at the measured ~51 k a migration now costs.

Backend: new migration `20260922175616_Baseline3` replacing `20260922012142_Baseline2` and the
eleven after it; new `deploy/baseline-2-migration-ids.txt`, `deploy/migrate-baseline-2-idempotent.sql`
and `deploy/adopt-baseline-3.sql`, all three kept forever; `.github/workflows/deploy.yml` uploads and
applies six scripts in order, with a comment per link.

Tests: `MigrationBaselineTests` gains a third link — **13 → 17 tests**. New: the Phase 16 id list is
ordered, distinct, twelve, non-overlapping with the two earlier links and sorting before
`Baseline3`; its idempotent script inserts exactly those twelve ids and not the new baseline;
`adopt-baseline-3.sql`'s three constants match the assembly and the id list; and a database stopped
**mid-Phase-16** is refused by the third adopt script until the idempotent script catches it up. The
existing Postgres-backed chain tests now run all six steps, and the schema-equivalence test compares
`Baseline3` against a database built by all 228 retired migrations in turn. The history assertions
were already generalised to `AllMigrations()` / `.Skip(1)` in HIS-105, so they needed no change —
which is what that generalisation was for.

Docs: `docs/backend/Shared/migrations.md` — three links, the six-script deploy order, the "a link
costs two files" rule, the five database states the chain handles, and what HIS-141 checked about
raw SQL.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~MigrationBaseline"` — **17/17, 0 skipped**, so the Postgres-backed tests really
ran. `has-pending-model-changes: none`.

## HIS-119 · The leaflet the patient was handed, named · 2026-09-22

- **A governed leaflet is not the instruction sheet §13 already prints.** That one
  (`MedicationInstructionsFeature`) is rendered from the structured order and the catalogue every
  time it is asked for, and has no version to record. §31 asks for something else: a document the
  hospital wrote, approved and version-controlled, so that **"which leaflet did this patient get"
  has an answer months later**. Both now exist, and the difference is written into the class doc of
  each so the next reader does not collapse them.
- **The counselling record names the version, not the leaflet.** Revising a leaflet must not
  retroactively change what a patient was handed, so `CounselingRecord.PatientLeafletVersionId`
  points at an immutable published revision. The handler checks it is published rather than trusting
  the client: the whole value of the field is that it is still true in three years.
- **A missing leaflet is visible, not silent.** The selection never comes back empty-handed. It
  returns one of four outcomes, and the three failures are **kept apart because their remedies
  differ**: nobody has written one (`NoLeafletAtAll`), one exists but not in this language
  (`NoLeafletInThatLanguage`, and the message names the languages that do exist), or one exists in
  this language with nothing published yet (`NoPublishedVersion`). Collapsing those three would send
  a pharmacist to write a leaflet that is already sitting in draft.
- **The medicine's own leaflet beats its class's**, and within a leaflet the newest published version
  wins — deliberately the same specificity ordering HIS-097's substitution rules use, for the same
  reason. A class leaflet is still handed over when there is no specific one: general beats none.
- **An interpreted conversation has no leaflet.** `CounselingLanguage.Interpreted` describes how a
  conversation happened, not a language a document is written in, so a leaflet cannot be created in
  it and selecting for it says so. Handing over the English leaflet because the interpreter spoke
  English would give the patient a document they cannot read and let the record claim otherwise.
- **A version with no document cannot be published**, which is the one check that stops a pharmacist
  "handing over" nothing; and **a published version is frozen** — a revision is a new version.
- **A counselling that did not happen cannot have handed over a leaflet.** Recording one against a
  refusal would make the refusal read as a partial success and the counter would stop chasing it.
  Enforced on the entity as well as in the validator, so it does not live only where a caller can
  skip it.
- **A retired version is retired, never deleted**, and the foreign key is `Restrict` for the same
  reason: a patient was handed it, and that record has to keep resolving.

Backend: new `Domain/Entities/Pharmacy/PatientLeaflet.cs` (`PatientLeaflet`,
`PatientLeafletVersion`); `CounselingRecord.PatientLeafletVersionId` with its guard;
`PharmacyAttachmentOwner.PatientLeafletVersion`; new
`Features/Pharmacy/Pickup/PatientLeafletFeature.cs` (`PatientLeafletSelector`, the per-dispense
selection, leaflet and version governance, the library query); new
`Configurations/Pharmacy/PatientLeafletConfigurations.cs` with one leaflet per subject per language;
seven endpoints on `PharmacyPickupController`. Migration `AddPatientLeaflets`.

Frontend: new `leaflets/leaflets.page.ts` — the leaflet library with its whole version history,
draft/attach/publish/retire, and a subject picked from the medication catalogue or the
`therapeutic-class` catalog, never typed. The document is an ordinary HIS-092 attachment classified
`CounselingMaterial`. English and Arabic.

Tests: new `PatientLeafletTests` — twelve, covering the subject rule, the interpreted refusal, the
unpublishable empty version, version numbering, the wrong document classification, the duplicate
subject, all three kinds of missing, specificity, supersession and retirement. Four more in
`PickupAndCounselingTests` for the hand-over link: the record naming the exact version, the refusal
that cannot carry one, the draft that cannot be handed over, and a dispense reporting its gaps per
medication.

Verify: `cd backend && dotnet build GreenLand.slnx -c Release && dotnet test
tests/GreenLand.Application.Tests -c Release --no-build --filter
"FullyQualifiedName~Counseling|FullyQualifiedName~Leaflet"` — **25/25** (12 before this task).
`npx nx run-many -t lint test build -p his-pharmacy` green.

## HIS-118 · An interchange that says what the dose becomes · 2026-09-22

- **Built on HIS-097, not beside it.** The decision comes from `SubstitutionGate.ResolveAsync`, so
  "most specific wins" is resolved in **exactly one place** — a second, differently-ordered resolution
  would have been the worst outcome of this task. The prescriber's agreement is HIS-097's
  `SubstitutionAcknowledgement`, raised through its own `Request`; there is no second acknowledgement
  path.
- **No parallel aggregate.** `MedicationAlternativeType.TherapeuticInterchange` already named this
  concept, so the protocol hangs off the `MedicationAlternative` row: conditions, dose mappings and
  an application record, all keyed to the relationship the hospital already approved. One record of
  which swaps are permitted, not two that can disagree.
- **The dose mapping is the point.** Pantoprazole 40 mg and omeprazole 20 mg are the same clinical
  decision and different numbers on the label, so an interchange without one is an invitation to
  dispense the ordered number of the wrong molecule. **Explicit pairs**, because real interchange
  tables are written as pairs and the equivalences are rarely linear — with a linear factor on the
  relationship as the fallback, and **the pair beating the factor**, deliberately mirroring HIS-097's
  own precedence.
- **No mapping and no factor invents nothing.** The evaluation reports the ordered dose and a null
  mapped dose: a visible gap rather than a silent one-for-one.
- **An unmet condition does not refuse the interchange — it prices it.** A pharmacist may have a
  reason the protocol's author did not foresee, so applying it anyway requires a written one and the
  record says `WasOutsideProtocol`. A forbidding rule *does* refuse, and a rule requiring the
  prescriber's agreement raises the request and waits. Three refusals with three different remedies,
  kept apart because they are different facts.
- **An unknown fact does not satisfy a condition.** A protocol whose age limit passes because nobody
  recorded a date of birth is worse than no protocol. Asserted on the entity rather than through the
  database, and **the test says why**: a pharmacy order requires a patient and a patient requires a
  date of birth, so the current shapes cannot produce the case — but the guarantee is what a later
  caller with looser data will rely on.
- **Conditions are a deliberately small, closed set** — minimum age, maximum age, same route. A
  condition this system could record but never check would read as a control and be none.
- **"Same route" is asked of the two concepts, not of the order.** The order carries a
  `MedicationRoute` enum and a concept carries a "route" catalog id, with no mapping between them; and
  a therapeutic interchange is a concept-level swap, so "does this change the route" is properly a
  question about the two medications.
- **The record keeps ordered versus dispensed at concept level**, which is the sentence a pharmacist,
  a prescriber and an auditor all need and which **is not derivable from a product code** — a dispense
  already says which product left the shelf, not that the molecule changed.

Backend: new `Domain/Entities/Pharmacy/TherapeuticInterchange.cs` (`InterchangeCondition`,
`InterchangeDoseMapping`, `InterchangeApplication`, `InterchangeConditionType`);
`MedicationAlternative.DoseConversionFactor`; new
`Features/Pharmacy/Substitution/TherapeuticInterchangeFeature.cs` (the gate over HIS-097's, the apply
command, protocol governance, three queries); new
`Configurations/Pharmacy/TherapeuticInterchangeConfigurations.cs` with unique indexes so one
interchange has one answer per condition kind and per ordered dose; five endpoints on
`PharmacySubstitutionController`. Migration `AddTherapeuticInterchangeProtocol`.

Tests: new `TherapeuticInterchangeTests` — fifteen, covering the explicit pair, the pair beating the
factor, the factor as fallback, no mapping inventing nothing, an unmet condition requiring a reason
and being recorded, a met condition passing cleanly, the unknown-fact guarantee, a forbidding rule,
the acknowledgement being raised once and waited on, the interchange applying once the prescriber
agrees, ordered-versus-dispensed at concept level, an unapproved swap, a generic alternative refusing
a protocol, and a re-save replacing rather than accumulating.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`--filter "FullyQualifiedName~Interchange|FullyQualifiedName~Substitution"` **27/27 on the first run**
(12 before this task), and the whole `GreenLand.Application.Tests` suite **2797/2800**.

**One of those three is new and is this task’s doing, reported rather than absorbed.**
`MigrationBaselineTests.MigrationsFolder_StaysUnderTheLineBudget` now fails: the folder holds
**636,958 lines across 23 files against HIS-135’s 600,000 budget**, and this task’s migration is what
crossed it (HIS-117’s run was clean). The guard’s own message says what it means — *“a routine squash
becoming due, not a fault”* — and the remedy is a new baseline, which is its own task with its own
adopt-script chain (HIS-060, HIS-134). It is escalated in STATUS and the LOG rather than fixed here,
because squashing the history is nowhere in this task’s Scope. The other two are the familiar
`ClinicalReference.VisitReasonSeed_CoversEveryDepartment` (pre-existing since HIS-029) and the
`NotificationCentreTests.Inbox_…` ordering flake.

## HIS-117 · Somebody now runs the committee · 2026-09-22

- **The shared committee model was reused, not copied.** As the controller's amendment said: a
  Pharmacy &amp; Therapeutics committee is a `Committee` row in HR and its meetings are
  `CommitteeMeeting` rows. No `FormularyCommittee`, no `FormularyMeeting`, no parallel decision type.
  `CommitteeDecision`'s `CaseReferenceType`/`CaseReferenceId` generic link already pointed wherever it
  was needed, so a formulary decision points at a `PharmacyAuthorizationRequest` with **no extension
  at all**.
- **One thing the shared model genuinely lacked, so it was added where it lives:** an agenda.
  `CommitteeAgendaItem` is now in `Domain/Entities/Hr/`, using the same generic-link convention for the
  same reason — **every** committee has an agenda, and a credentialing committee works through
  privilege requests exactly as this one works through formulary requests. Putting it in Pharmacy
  would have meant HR building the same table again.
- **The decision writes the formulary entry, in one act.** A committee decision that did not change
  the formulary would be minutes nobody acted on; a formulary entry with no decision behind it is what
  §6's governance requirement exists to stop. Both are written in one unit of work, so a status in
  force always has a meeting behind it. The effective dating is the repo's existing
  `FormularyEntry.SupersedeWith`, which closes the previous decision **the day before** the new one
  takes effect — so an order placed earlier keeps the status that was in force then.
- **The agenda is built from the requests rather than typed.** A request that never reached an agenda
  is the failure this exists to prevent: HIS-085 routed a request, and nobody ran the committee it was
  routed to. Building it again adds only what is new.
- **A patient-level request is not tabled.** A non-formulary request for one patient is a clinical
  authorization HIS-085 already routes; tabling it would put a single patient's prescription in front
  of a governance committee.
- **Deferring is a real outcome, not a failure to decide.** The request stays open and the item can be
  tabled at the next meeting — which is why `CommitteeDecisionOutcome` has four members and not two,
  as its own doc comment already argued.
- **Two domain rules caught the test world, and both were respected rather than worked around.** The
  requester and the decider had to become different people, because `PharmacyAuthorizationRequest`
  refuses to let the person who raised a request decide it — a committee chair deciding their own
  submission is exactly what that rule exists to stop. And a committee decision is attributed to an
  **employee**, not a user account, so an account with no employee record is told so rather than
  having the decision recorded anonymously. There is a test for that refusal.
- **The minutes needed one small extension to HIS-092:** `PharmacyAttachmentOwner` gains
  `CommitteeMeeting`. The classification did not need one — `FormularyDecision` already said "a
  formulary committee's decision, minutes or evidence review".

Backend: new `Domain/Entities/Hr/CommitteeAgendaItem.cs` and its EF configuration (with a unique index
so one case appears once on one agenda); new
`Features/Pharmacy/Formulary/FormularyCommitteeFeature.cs` (agenda build, decision, defer/withdraw,
meetings query); `PharmacyAttachmentOwner.CommitteeMeeting`; four endpoints on `FormularyController`.
Migration `AddCommitteeAgendaItems`.

Frontend: new `formulary/committee.page` at `/formulary/committee` with a nav entry beside the
formulary itself; `formulary.models.ts` and `formulary.service.ts` gain the committee types and calls;
en/ar strings. The decision dialog mirrors the server rule — the status and effective-date fields
appear only for an approval, because only an approval changes the formulary.

Tests: new `FormularyCommitteeTests` — eleven, covering the agenda built from open requests, an
already-decided request not being re-tabled, a held meeting taking no more items, rebuilding adding
only what is new, the approval writing the entry, the supersession closing the previous one the day
before, rejection and deferral each leaving the formulary alone, the validator refusing an approval
with no status or date, the double decision, the account with no employee record, and a meeting
reporting its minutes.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`--filter "FullyQualifiedName~Formulary|FullyQualifiedName~Committee"` **23/23** (12 before this task), the
whole `GreenLand.Application.Tests` suite **2783/2785** (the two are
`ClinicalReference.VisitReasonSeed_CoversEveryDepartment`, pre-existing since HIS-029, and the known
`NotificationCentreTests.Inbox_…` ordering flake), and
`npx nx run-many -t lint test build -p his-pharmacy` green (118 frontend tests).

## HIS-116 · A statement a regulator can check · 2026-09-22

- **One correction to the block's premise, verified before building.** It says HIS-090 "adds the
  matrix, not the reporting" — but a register **export already existed**, with an access record
  capturing who, what range, what format and how many rows. What was genuinely missing is the three
  things that make it *reportable*: a **hash**, a **statement that ties opening to closing**, and a
  **mismatch against Inventory**.
- **A row count says two exports were the same size; a digest says they were the same export.**
  `ControlledAccessRecord` gains `ContentHash` — SHA-256 over the canonical rows, culture-invariant,
  ordered, and **carrying no generation timestamp**, so re-running the same period for the same data
  reproduces it. That is the whole meaning of "re-derivable", and there is a test that exports twice
  three days apart and asserts the digests match, and another that changes one entry and asserts they
  do not.
- **The opening balance is derived, never stored.** Everything before the window, signed by entry
  type. A stored opening would only ever be right for the periods somebody thought of in advance; a
  derived one lets any period be produced at any time.
- **The columns are kept apart rather than netted.** A line with 40 received and 40 wasted is not the
  same fact as a line with nothing moving, and a regulator is asking about exactly that difference.
  The statement still restates its own arithmetic — opening + inbound − outbound + adjustments =
  closing — and a test asserts it the way a regulator would check it.
- **Adjustments are summed signed.** A reversal and a count adjustment can go either way, and a
  statement reporting their absolute value would not close.
- **A disagreement with Inventory is listed, never netted.** Silently correcting the register to match
  the shelf is how a diversion becomes a rounding difference. Both numbers and the difference are
  reported, with different guidance each way: the register holding **more** than the shelf calls for a
  count and an investigation; the shelf holding more says **find the movement** rather than adjust the
  register. The statement reports itself as not reconciled and the page says it cannot be filed.
- **The mismatches travel inside the exported content**, not in a separate file. An export that
  dropped them would be a clean-looking document the register does not support.
- **Per schedule, because a regulator asks for Schedule II and not for "everything at this
  location".** The category lives on the medication concept, so the narrowing happens where the
  concept is known rather than in the entry query.

Backend: new `Features/Pharmacy/ControlledDrugs/ControlledPeriodStatementFeature.cs` (the statement
query, the export command, a shared builder so both produce identical arithmetic, and a canonical
renderer that is what gets hashed); `ControlledAccessRecord` gains `ContentHash` and
`ControlledCategoryItemId`; two endpoints on `ControlledCustodyController`. Migration
`AddControlledExportHash`.

Frontend: new `controlled/controlled-statement.page` at `/controlled/statement` with a nav entry
beside the custody chain; `controlled.models.ts` and `controlled.service.ts` gain the statement types
and calls; en/ar strings. The digest is **shown** rather than hidden — a person filing the statement
needs to be able to quote it.

Tests: new `ControlledPeriodStatementTests` — eleven, covering the arithmetic closing with entries on
both sides of the window, signed adjustments, a period with no movement carrying its opening through,
the schedule narrowing, both directions of mismatch, a reconciled statement, the export record's
fields, the digest reproducing across two runs, a different digest for different data, and the
mismatches appearing in the exported content.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`--filter "FullyQualifiedName~Controlled"` **48/48** (37 before this task), the whole
`GreenLand.Application.Tests` suite **2771/2772** (the one failure is
`ClinicalReference.VisitReasonSeed_CoversEveryDepartment`, pre-existing since HIS-029), and
`npx nx run-many -t lint test build -p his-pharmacy` green (118 frontend tests).

## HIS-115 · Dispatched is not done · 2026-09-22

- **The contract is the deliverable, and it deliberately guesses at no protocol.**
  `IPharmacyDeviceAdapter` says: here is a transport you claim to serve, here is something to send,
  tell me whether the device took it. It says nothing about ZPL, about a vendor's XML, or about how a
  carousel numbers its totes — inventing any of that would produce an adapter that fits no real
  machine. `Payload` is an opaque string and `CommandType` is free text, because the verbs are the
  vendor's.
- **The one rule everything else serves: an accepted command is not a finished one.** A printer may be
  out of labels; a cabinet may have refused the drawer. `DeviceDispatchResult.Ok` means the device
  *took* it. Only `Acknowledged` counts as done, and `IsComplete` is a property on the entity so
  nobody has to remember.
- **`TimedOut` is deliberately not `Failed`.** A failure knows what went wrong; a timeout means the
  label may well have printed and **nobody knows**. Those are different things to tell a pharmacist,
  so they are different statuses, and the reconciliation sweep exists to stop "sent" quietly becoming
  "fine".
- **A late acknowledgement is accepted and clears the timeout.** The machine did the thing, just
  slowly, and a record that still said "timed out" would send somebody to look at a job that had
  already finished.
- **The replay guard is a database index, not just a read.** `(PharmacyDeviceId, CorrelationKey)` is
  unique, so two callers retrying at once cannot both get past the dispatcher's check and print two
  labels. The same key returns the first command; the device is never asked twice.
- **The simulator does not acknowledge its own work.** It is not the device. A simulator that answered
  on the machine's behalf would hide exactly the failure this contract exists to expose — so the test
  that dispatches through it asserts the command is *not* complete.
- **`VendorName` is free text, never an enum**, for the reason HR's `BiometricDevice` already records:
  the moment a manufacturer becomes an enum member, integrating the next one becomes a code change.
- **`pharmacy:devices:acknowledge` is granted to no job title, and the role-model guard made me say so.**
  `PharmacyRoleModelTests` refuses a pharmacy permission that no baseline role grants unless it is listed as
  deliberately unassigned with a reason. Confirming that a device carried out a command is the **machine’s** act:
  putting it on a job title would let a technician mark a label printed by hand, which is precisely the
  “sent quietly means fine” failure this whole contract exists to prevent.
- **The HTTP adapter lives in `GreenLand.Infrastructure`, not in the Application layer.** It needs a
  pooled `HttpClient` — and an adapter in a different assembly from its contract is the point rather
  than an accident, which is what a vendor integration will be.

Backend: new `Domain/Entities/Pharmacy/PharmacyDevice.cs` (`PharmacyDevice`, `PharmacyDeviceCommand`,
kind/transport/status enums); new `Features/Pharmacy/Devices/PharmacyDeviceAdapter.cs` (the contract),
`ReferenceAdapters.cs` (file-drop and simulator) and `PharmacyDeviceFeature.cs` (dispatcher, registry
commands, acknowledgement, reconciliation, two queries); new
`Infrastructure/Services/HttpPharmacyDeviceAdapter.cs`; new
`Configurations/Pharmacy/PharmacyDeviceConfigurations.cs` with the unique replay index; new
`Controllers/Pharmacy/PharmacyDevicesController.cs`; four permissions
(`pharmacy:devices:read|dispatch|acknowledge|govern`), with **acknowledge held by the integration
account rather than by a person**. Migration `AddPharmacyDeviceRegistry`.

Docs: new `docs/backend/Pharmacy/DEVICE-ADAPTERS.md` — what to implement, what the contract
deliberately leaves to the vendor, how to choose a correlation key that survives your own retries, and
why returning success for a job you have not seen finish defeats the design.

Tests: new `PharmacyDeviceTests` — fifteen, covering dispatched-is-not-done, the simulator declining
to acknowledge, replay on the same key and on a different device, the timeout window from both sides,
the late acknowledgement, the double acknowledgement, a refusing device, a transport with no adapter
registered, an inactive device, a transport configured with no endpoint, and the real file-drop
adapter writing to a scratch directory and containing a hostile correlation key.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`--filter "FullyQualifiedName~Device"` **15/15** (1 before this task), and the whole
`GreenLand.Application.Tests` suite **2759/2761** — the two are
`ClinicalReference.VisitReasonSeed_CoversEveryDepartment` (pre-existing since HIS-029) and the known
`NotificationCentreTests.Inbox_…` ordering flake.

## HIS-114 · A TPN number nobody acted on now refuses the bag · 2026-09-22

- **The calculations already existed and were not rewritten.** `NutritionFeature.cs` computes volume,
  calories, milliosmoles and osmolarity from the governed component profiles, and already reports what
  it cannot calculate rather than filling a number in. This task is the safety half: **a computed
  number nobody acts on is not a safety control.**
- **The block assumed something the system did not have.** "A configured osmolarity ceiling for a
  peripheral line" needs the system to know which vein the bag is for — and `Peripheral` matched
  **nothing** in `backend/src` except an unrelated neuropathy seed entry. `CompoundingOrder` now
  carries `NutritionAccessRoute`, because **1,875 mOsm/L is routine down a central line and causes
  thrombophlebitis in a peripheral one**. Two tests make exactly that point: the same bag, the same
  numbers, refused peripherally and made centrally.
- **The refusal is at the moment somebody would make the bag, not at release.** A precipitating
  admixture that has already been compounded is waste and a near miss, not a save. `RecordPreparation`
  refuses with the breached limit named and the actual figures in the message.
- **Calcium-phosphate roles are governed, not matched on a name.** `NutritionComponentProfile` gains a
  `Role` and a `PrecipitationFactorPerUnit`; a hospital that renames "calcium gluconate 10%" would
  otherwise silently stop being checked. A factor without a role is refused at configuration time,
  because a number the check never reads is worse than absent — it looks configured.
- **Three things that deliberately do not refuse**, each reported instead: a bag with **no access
  route** (the ceilings were never applicable to it), a bag with an **unconfigured component** (the
  osmolarity could not be computed), and a calcium or phosphate component with **no precipitation
  factor**. "Could not tell" is a different statement from "unsafe", and a system that blocked every
  bag it could not fully evaluate would be switched off within a week. A bag with **calcium but no
  phosphate** is not unevaluable at all — it takes both to precipitate.
- **The factors are snapshotted onto the batch.** A profile is edited in place, so "which version was
  in force" has no answer to read back; what somebody actually asks about a bag made last month is
  "what numbers produced these totals". `PreparationNutritionFactor` keeps them, and a test changes
  the governed dextrose figure afterwards to prove the batch record does not move with it.
- **The vectors are the published constants, not the code's own output** — dextrose monohydrate
  3.4 kcal/g and 5.5 mOsm/g, crystalline amino acids 4 kcal/g and 10 mOsm/g. 250 g plus 50 g in one
  litre is 1,050 kcal and 1,875 mOsm/L, and the test asserts those figures, so a pass says the code
  agrees with the pharmacopoeia rather than with itself.
- **The worksheet already showed the totals** (checked before building, as the block asked). What it
  gains is the access-route picker and one message per limit, coloured by verdict.

Backend: new `Domain/Entities/Pharmacy/NutritionSafety.cs` (`NutritionAccessRoute`,
`NutritionComponentRole`, `NutritionSafetyLimitType`, `NutritionSafetyLimit`,
`PreparationNutritionFactor`); new `Features/Pharmacy/Compounding/NutritionSafetyFeature.cs`
(evaluator, limit configuration, access route, query, factor snapshot);
`NutritionComponentProfile` gains `Role` and `PrecipitationFactorPerUnit`;
`CompoundingOrder.NutritionAccessRoute`; `RecordPreparationCommandHandler` refuses a breach and
captures the snapshot; new `Configurations/Pharmacy/NutritionSafetyConfigurations.cs`; five endpoints
on `CompoundingController`. Migration `AddNutritionSafetyLimits`.

Frontend: `compounding.models.ts` and `compounding.service.ts` gain the safety types and calls; the
compounding **order detail** gains the access-route picker and the limit verdicts under the totals it
already displayed; en/ar strings.

Tests: new `NutritionSafetyTests` — eleven, covering the published vectors, the peripheral refusal and
the central pass on the same bag, the missing route, the unconfigured component, the precipitation
breach, calcium without phosphate, the unconfigured precipitation factor, both configuration-time
refusals, and the factor snapshot surviving a change to the governance.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`--filter "FullyQualifiedName~Nutrition|FullyQualifiedName~Tpn"` **26/26 on the first run**,
`npx nx run-many -t lint test build -p his-pharmacy` green (118 frontend tests).

## HIS-113 · A chemotherapy dose now has something to be measured against · 2026-09-22

- **There was no regimen library at all.** `Regimen` appeared **zero** times in `backend/src`, and
  `CompoundingOrder` carried a formula version, a patient and a quantity but **no protocol, cycle or
  day**. A chemotherapy batch could say what recipe it followed and not what treatment it was part of,
  so there was nothing for a dose to be judged against.
- **Modelled on the formula library on purpose, not merely similarly.** `OncologyProtocol` +
  `OncologyProtocolVersion` is `CompoundingFormula` + `CompoundingFormulaVersion`'s split, sharing its
  `FormulaVersionStatus` and its rule: a published version is immutable and the way to change a
  regimen is to draft the next one. That is what lets a course given last year still explain the dose
  it used.
- **A band is a range to judge against, never a dose to calculate.** `PreparationClinicalContext`
  already states outright that the system does not compute body surface area, because dose formulas
  are clinical policy (§35). Nothing here changes that: the band check reads a BSA a pharmacist
  verified, with its governed formula named, and scales an **approved range** by it. **The test suite
  ran straight into that rule** — the entity refused a BSA that did not name the formula behind it,
  which is exactly the guard working.
- **"75" means nothing without a basis.** `OncologyDoseBasis` says whether a number is flat, per m² or
  per kg. **AUC dosing is recorded and deliberately not evaluated**: Calvert-style dosing needs renal
  function and a governed formula, so the band reads correctly in the library and the judgement stays
  with the pharmacist.
- **The dose judged is what actually goes in the bag** — the recipe's quantity scaled from the
  version's expected yield to the batch requested. No second "ordered dose" field to drift out of step
  with the number that reaches the ledger.
- **Five verdicts, and two of them are refusals to guess.** `NoBandForThisDay` is a drug the regimen
  does not call for on that day; `CannotEvaluate` is a band that could not be applied — no verified
  BSA, a unit mismatch, or an AUC basis — **named, rather than passed**. Comparing two numbers in
  different units is how a tenfold error survives a check, so a unit mismatch is reported instead of
  judged.
- **An off-protocol dose is not refused; it is made impossible to do silently.** Reducing a cytotoxic
  for toxicity is ordinary oncology. What the system insists on is a **coded reason and a second
  pharmacist**, and until both are there `ReleasePreparationCommand` will not release the batch. The
  entity refuses a self-check, and recording a new reason **clears any second check already given** —
  the second pharmacist agreed with the reason they read.
- **Re-placing an order clears its verdicts and their deviations.** A reason given for yesterday's
  cycle and day does not justify today's.
- **The gate is permissive by default.** An order in no regimen has no checks and releases exactly as
  before, so this can never become a reason a nutrition bag cannot be released.

Backend: new `Domain/Entities/Pharmacy/OncologyProtocol.cs` (`OncologyProtocol`,
`OncologyProtocolVersion`, `OncologyProtocolDay`, `OncologyProtocolDoseBand`, `OncologyDoseBandCheck`,
`OncologyDoseBasis`, `OncologyDoseVerdict`); new
`Features/Pharmacy/Oncology/OncologyProtocolFeature.cs` (library commands, placement + evaluation,
deviation and second check, the release gate, three queries);
`CompoundingOrder.OncologyProtocolVersionId`/`CycleNumber`/`ProtocolDayNumber` with `PlaceInProtocol`;
`CompoundingProductionFeature` asks the new gate beside the environmental one; new
`Configurations/Pharmacy/OncologyProtocolConfigurations.cs`; new
`Controllers/Pharmacy/OncologyProtocolsController.cs`; four permissions
(`pharmacy:oncology-protocols:read|author|publish|deviate`), with the **second check deliberately on
`pharmacy:compounding:release`** so the person who deviates is not the one who confirms it; a seeded
`oncology-dose-deviation` catalog. Migration `AddOncologyProtocols`.

Frontend: new `compounding/protocols.page` (the library, beside `formulas.page`), `oncology.models.ts`
and `oncology.service.ts`; the compounding **order detail** gains the placement picker and the dose
verdict table with the deviation and second-check actions. Routed at `/protocols` with a nav entry
next to the master formulas, en/ar strings for every key.

Tests: new `OncologyProtocolTests` — fourteen, covering the published version's immutability, a draft
refusing to be treated under, a day outside the cycle, all five verdicts, the per-m² band scaling by a
verified BSA and refusing to guess without one, the unit mismatch, the deviation needing both halves
(including the self-check refusal), a re-placement clearing the old verdicts, and an order in no
regimen releasing as before.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`--filter "FullyQualifiedName~Protocol|FullyQualifiedName~Preparation"` **22/22**,
`npx nx run-many -t lint test build -p his-pharmacy` green (118 frontend tests).

## HIS-112 · The IV room is a control, and now it can say so · 2026-09-22

- **Nothing existed.** No environmental entity of any kind, and the only trace of a work area was
  `CompoundedPreparation.WorkAreaReference` — **a free-text string**. "ISO5 Hood A", "Hood A" and
  "hood a" are one hood to a pharmacist and three rooms to a query, so no release gate and no
  excursion sweep could have been written against it. `CleanRoomWorkAreaId` is now the structured
  relation; the free-text note stays for batches recorded before any of this, rather than being
  assigned an area nobody chose.
- **A reading is an event, not a row of nullable columns.** `EnvironmentalReading` groups what the
  gauges said at one moment; `EnvironmentalReadingValue` is one gauge. An ante-room with no particle
  counter has **no particle reading, not a null one**, and a parameter the area has no limit for is
  recorded and **does not judge** — reporting the number beats inventing a specification for it.
  `IsWithinLimits` is computed at recording and stored, so a limit edited later cannot rewrite
  history.
- **The excursion window starts at the last GOOD reading, not at the bad one.** All the room can tell
  anyone is that it was in specification at 07:15 and out of it at 13:40; everything compounded in
  between was made in conditions nobody can vouch for. Starting at the breach would sweep only what
  came after the alarm and **quietly release the hours actually in question**.
- **The sweep runs again when the excursion closes**, and is idempotent for that reason: a batch
  compounded after the alarm and before the room recovered is exactly what a one-shot sweep at
  opening time would miss. `AGoodReading_ClosesTheExcursion_AndTheSweepCatchesWhatWasMadeAfterTheAlarm`
  pins both halves.
- **The release gate is permissive by default** (HIS-093's rule). A batch with no monitored area, and
  an area nobody has asked to gate, release exactly as they did before this shipped — switching
  `BlocksReleaseWithoutReading` on is the facility's deliberate act, not something that stops the IV
  room the morning the feature lands. Where it does gate, it refuses two ways: **an excursion covering
  the batch has not been judged**, or **no within-limits reading covers it**.
- **There is deliberately no third refusal for "a reading covers it but the room was bad".** Every
  out-of-limits reading opens or joins an excursion, so the excursion is the single place that
  judgement lives; a separate refusal on the raw reading could only **overrule a pharmacist who had
  already released that excursion on the same evidence**. For the same reason a *released* excursion
  counts as cover in its own right — otherwise a batch made before the area ever gave a within-limits
  reading would stay refused forever however the excursion was judged.
- **The gate lives beside the hazardous double-check, not inside the entity.** `CompoundedPreparation`
  cannot see readings, and `IEnvironmentalReleaseGate` is asked the same way `IColdChainGate` and
  `IOutpatientRefillGate` are — one service, so nothing re-derives what "a valid reading" means.
- **Releasing an excursion does not release the batches.** It lifts the environmental hold and leaves
  each batch to its own independent second check, which is a different control belonging to a
  different pharmacist. `Releasing_LiftsTheHold_AndLeavesEachBatchToItsOwnCheck` asserts the batch is
  still `AwaitingCheck` afterwards.
- **No `Destroyed` decision, deliberately.** It mirrors `ColdChainDecision` minus that one: destroying
  a batch is already its own command against one preparation and carries its own judgement, and a
  sweep-wide destroy would be a blunt instrument applied to work somebody may still salvage.
  Quarantine holds them; destruction stays a decision per batch. Holding also **leaves a rejected or
  destroyed batch alone**, because overwriting a pharmacist's specific coded reason with "the room was
  out of specification" replaces a better record with a worse one.
- **The HIS-104 guard caught this task's own defect.** The first sweep hung new
  `EnvironmentalExcursionPreparation` rows off an excursion read back from the database, so their
  inserts would have become updates of rows nothing ever wrote. The interceptor refused the save with
  the exact message HIS-104 wrote for it. Both that and the limits-on-update path now say `Add`
  outright.

Backend: new `Domain/Entities/Pharmacy/CleanRoomMonitoring.cs` (`CleanRoomWorkArea`,
`EnvironmentalLimit`, `EnvironmentalReading`, `EnvironmentalReadingValue`, `EnvironmentalExcursion`,
`EnvironmentalExcursionPreparation`, `EnvironmentalParameter`, `EnvironmentalExcursionDecision`); new
`Features/Pharmacy/Environment/EnvironmentalMonitoringFeature.cs` (govern, record, decide, three
queries and the gate); `CompoundedPreparation.CleanRoomWorkAreaId`; `CompoundingProductionFeature`
carries it and asks the gate on release; new `Configurations/Pharmacy/EnvironmentalMonitoringConfigurations.cs`
with a partial unique index that allows **one open excursion per area**; new
`Controllers/Pharmacy/CleanRoomController.cs`; four permissions in `IdentitySeeder`
(`pharmacy:environment:read|record|decide|govern`) split so the technician who takes the readings is
not the pharmacist who judges them. Migration `AddCleanRoomEnvironmentalMonitoring`.

Frontend: new `his-pharmacy/src/app/clean-room/` (models, service, page, styles), routed at
`/clean-room` with a nav entry, en/ar strings for every key.

Tests: new `EnvironmentalMonitoringTests` — fourteen, covering every gate outcome, the window
starting at the last good reading, the closing sweep, a second breach joining the open excursion, an
unlimited parameter not judging, quarantine holding the swept batches, release leaving them to their
own check, a decided excursion refusing a second decision, and the list saying when each area was last
read, and a released excursion covering a batch that no good reading ever did.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`--filter "FullyQualifiedName~Environmental|FullyQualifiedName~Preparation"` **22/22**,
`npx nx run-many -t lint test build -p his-pharmacy` green (118 frontend tests).

## HIS-111 · A shortage appears when the demand appears · 2026-09-22

- **The gap was documented in the code that had it.** `PharmacyStockWorklistProjector`'s own comment:
  *"Pharmacy orders themselves (the 'open demand' half of a stock-out) are re-checked on the next
  stock event for the item; a stock-out with no demand yet is not a worklist line until an order
  arrives and stock moves."* A worklist line needs demand **and** a stock figure, and only Inventory
  events triggered the check — so **an order written against an already-empty shelf moved nothing**
  and the shortage stayed invisible until the next unrelated stock event for that item. On a
  slow-moving medication, days.
- **The event the block named did not exist.** `PharmacyOrder` raised exactly one domain event
  (restricted antimicrobials) and nothing for being created or assigned, so
  `PharmacyOrderQueuedDomainEvent` is new. Scope covers it: "event + projector subscription".
- **Raised on assignment, not on creation**, because the worklist is per warehouse and an order with
  no location yet has no shelf to be short in. `AssignToLocation` is the moment an order becomes
  demand a particular pharmacy can fail to meet. Only a live, open version raises: a superseded
  version is not demand any more.
- **It evaluates every item the medication could be filled from**, not only the preferred product's.
  A pharmacist who is out of the preferred brand and holding an alternative is **not** short, and a
  worklist that said otherwise would be crying wolf.
- **No inbox guard, and the test says why.** The evaluator recomputes a worklist entry's state rather
  than applying a delta, so a redelivered event lands on the same row —the same reasoning the
  Inventory-side projector already records for itself. `TheSameQueuedEventTwice_LeavesOneLine` pins
  it.
- **An order with no medication touches nothing.** It cannot be short of anything in particular and
  belongs on the unmapped list, which is a different list.

Backend: new `PharmacyOrderQueuedDomainEvent` in `Domain/Events/Pharmacy/PharmacyDomainEvents.cs`;
`Domain/Entities/Pharmacy/PharmacyOrder.cs` (`AssignToLocation` raises it);
`Features/Pharmacy/Stock/PharmacyWorklistFeature.cs` (new `PharmacyOrderStockWorklistProjector`).
**No migration** — an event and a subscription, no schema.

Tests: `PharmacyWorklistTests` gains three — the stock-out opening with no stock event at all, the
duplicate event leaving one line, and the unmapped order touching nothing. The existing
`StockOut_NeedsOpenDemand_AndCountsIt` still documents the Inventory-side path, unchanged.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors),
`--filter "FullyQualifiedName~PharmacyWorklist"` **8/8**, and the whole
`GreenLand.Application.Tests` suite **2706/2708** — the two are
`ClinicalReference.VisitReasonSeed_CoversEveryDepartment` (pre-existing since HIS-029) and the known
`NotificationCentreTests.Inbox_…` ordering flake.

## HIS-110 · A pharmacy quantity says what it counts · 2026-09-22

- **The assumption this ends.** `PharmacyOrder.RequestedQuantity` was documented as "in dispensing
  units" and `CompoundingIngredientUse.Quantity` as nothing at all. **"30" against a ten-tablet box
  is 30 tablets to a prescriber and 30 boxes to a storeman**, and nothing in either row said which.
  Both now carry `QuantityUnitOfMeasureId`, following the precedent `DispenseLine` already set.
- **The sharpest proof is a pair of tests on the same order.** Counted in boxes, "3" holds **3
  boxes**; counted in tablets, "30" holds **3 boxes** too — the same shelf movement from numbers that
  differ tenfold, because the conversion is now doing the work the convention used to.
  `PharmacyReservationFeature` passed `null` as the unit — literally "assume the default" — and now
  passes the order's own.
- **Nothing was converted; only recorded.** The migration infers what each existing quantity already
  means: an ingredient use takes the item's **base unit**, because its number goes straight to
  `StockIssueRequest` and has therefore always *been* stock units; an order takes the dispensing unit
  of the single preferred active product for its medication. **No number changes.** A row whose unit
  cannot be inferred is left null and behaves exactly as it did, which the third test asserts
  directly.
- **A null unit is not broken, it is assumed** — and that is why the report exists. The readers still
  fall back to the product's default, so nothing announces itself; the assumption is right nearly
  always and silently wrong the once. `UnitlessQuantitiesQuery` lists what is left **and names the
  unit each row is currently being treated as**, which is the difference between a visible gap and a
  silent guess.
- **The report reports what the readers actually assume**, not the tidier thing: preferred product
  first, then any active product, because "no preferred product" is the commonest reason a unit could
  not be inferred in the first place, and a report that went blank in exactly that case would be
  useless.
- **The ingredient input deliberately did not gain a unit.** Its number goes straight to the ledger,
  so letting a caller supply a different unit would change issue quantities without the caller
  knowing. Recording the truth about what the number already is makes a later change **explicit
  rather than inherited**; the field is there when somebody wants it.
- **The outpatient prescription can now say which unit a prescriber meant** (`QuantityUnitOfMeasureId`
  on `EnterExternalPrescriptionCommand`, defaulting to null), which is the one place a mixed-unit
  quantity enters the system from outside.

Backend: `Domain/Entities/Pharmacy/PharmacyOrder.cs` and `CompoundingIngredientUse.cs` (the field,
carried through `Create` and `Amend`); `Features/Pharmacy/Dispensing/PharmacyReservationFeature.cs`
(sizes the hold from the order's unit); `Features/Pharmacy/Compounding/CompoundingProductionFeature.cs`
(records the item's base unit on every new use); `Features/Pharmacy/Outpatient/OutpatientPrescriptionFeature.cs`;
new `Features/Pharmacy/MedicationCatalog/UnitlessQuantityFeature.cs`. Migration
`AddPharmacyQuantityUnits`, with both inference backfills.

Tests: `MedicationProductUnitConversionTests` gains six — boxes vs tablets on the same order, the
null-unit order still holding what it always held, a stock-unit round trip, and the report both
listing an unmapped row with its assumed unit and leaving a mapped one alone.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`--filter "FullyQualifiedName~UnitConversion|FullyQualifiedName~PharmacyOrder"` **35/35**, and the
whole `GreenLand.Application.Tests` suite **2704/2705** — the one failure is
`ClinicalReference.VisitReasonSeed_CoversEveryDepartment`, pre-existing since HIS-029. Migrations
folder 281,927 lines against HIS-135's 600,000 budget.

## HIS-109 · Verification says what it did to the stock · 2026-09-22

- **One discarded return value was the whole defect.** `VerificationFeature.cs` called
  `ReserveForVerifiedOrderAsync(order, …)` and threw the result away, so a pharmacist signed an order
  and was told nothing about whether its stock had been claimed — and found out at the shelf. The
  outcome type already carried everything needed; nothing had to be invented.
- **The rule that must not change, and did not:** verification **never fails for want of stock**. A
  hold that cannot be placed is reported as not placed and the dispense goes on exactly as before.
  This task makes the outcome visible; it does not make verification stricter. There is a test that
  the signature stands when the hold is refused.
- **There is no "held 2 of 3", and the DTO says so.** `StockGateway.ReserveAsync` is all-or-nothing:
  either the whole quantity is held or none of it is, and the reason names which of about ten
  specific things stopped it — "No eligible lot to hold at this location" being the nearest thing to
  a short lot. A partial hold would be a **multi-lot reservation**, which does not exist; the block's
  example phrasing implied one. Recorded in the DTO's own doc comment so the next reader does not go
  looking for a feature that was never built.
- **The screen says which, in plain words.** "Stock held: 3 for this order", or "No stock was held —
  Policy does not hold stock for this medication at this location. The order is verified; the
  dispense goes on as before." Rendered as *success* or *info*, never as an error, because it is not
  one.
- **The re-size on amendment already worked; what was missing was proof.** Intake releases the
  superseded version's hold when it supersedes it, and the new version claims its own when somebody
  verifies it — two halves that existed separately and had never been tested together. The new test
  drives the arithmetic in between: the first hold is genuinely **released** rather than left
  occupying the shelf, the second is for the **new** quantity, and the shelf is short by the second
  only.
- **A rejected verification reports no hold at all**, rather than reporting a hold of nothing: it
  gives any earlier hold back, which is a different act from failing to place one.

Backend: `Features/Pharmacy/Verification/VerificationFeature.cs` — new `VerificationReservationDto`
and `VerificationResultDto`, the command returns the latter instead of a bare `Guid`, and the handler
keeps the outcome it used to discard. Nothing else changed: the reservation service, its outcome
type and its ten reasons are all as they were.

Frontend: `queue/queue.models.ts` (`VerificationReservation`, `VerificationResult`),
`queue/queue.service.ts`, `queue/order-review.page.ts`, en/ar i18n.

Tests: `PharmacyReservationTests` gains four — the outcome when a hold is placed, the outcome and
the standing signature when it is refused, the empty outcome on a rejection, and the amendment
re-size end to end. Five existing call sites updated for the richer return type (`.Value` →
`.Value.Id`).

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors),
`--filter "FullyQualifiedName~Reservation|FullyQualifiedName~Verify"` **34/34**, the whole
`GreenLand.Application.Tests` suite **2697/2699**, and
`nx run-many -t lint test build -p his-pharmacy --configuration=production` green (118 specs). The
two suite failures are `ClinicalReference.VisitReasonSeed_CoversEveryDepartment` (pre-existing since
HIS-029) and the known `NotificationCentreTests.Inbox_…` ordering flake.

## HIS-108 · The ward floor-stock list a pharmacy manager could not edit · 2026-09-22

- **One of the two screens the block asked for already existed, so only the other shipped.** The
  amendment told me to verify that against `floor-stock/floor-stock.page.ts` before building, and it
  was right to: that page already shows the **run and its variance view** — on-hand against par and
  max, the variance, what the ward consumed, and the suggested top-up per line — and it already
  starts a run and confirms receipt with a witness. **The list behind it was the gap.**
- **What was missing.** `saveList` existed on the service and **nothing in the app called it**. A ward
  that needed its paracetamol par raised from 20 to 40 had to ask somebody who could reach the
  endpoint.
- **Named so the two runs cannot be confused**, as the amendment required: "Ward floor-stock lists",
  routed at `/floor-stock/lists`. HIS-076's `replenishment/` page is a **pharmacy restocking itself**
  from Inventory — a department requisition, where the pharmacy asks and Inventory fulfils. A ward
  top-up is the opposite movement: pharmacy → ward, an Inventory transfer against this list. Nothing
  was extended, renamed or merged, and a ward run still creates no requisition.
- **The controlled, high-alert and witness flags are shown and never set.** The server derives them
  from the medication catalogue when the list is saved, and drops products no longer approved — the
  behaviour HIS-093 tested. Letting a ward set its own controlled flag would let a ward decide a drug
  is not controlled, so the editor sends only the three fields the command accepts per line:
  product, par, max.
- **A maximum below its par is refused before saving, naming the product.** It reads as a typo and it
  is one, but left in place it makes every run propose a top-up that its own ceiling immediately
  refuses — a ward that quietly never gets restocked.
- **The editor refills from what was stored, not from what was sent.** After a save the list is
  re-read, so a product the server dropped as unapproved disappears from the editor instead of
  lingering there looking saved.
- A product already on the list is ignored rather than added twice: two par levels for one shelf is
  not a thing a ward can have.

Frontend: new `floor-stock/floor-stock-lists.page.{ts,scss}` and `floor-stock/floor-stock-lists.spec.ts`;
`app.routes.ts`, `shared/pharmacy-nav.component.ts`, en/ar i18n. **No backend change and no new
service method** — `FloorStockService.saveList` has existed since HIS-078 and simply had no caller.

Verified: `npx nx run-many -t lint test build -p his-pharmacy --configuration=production` green —
lint clean, **118 specs** (was 112), production build green, en/ar parity at 2,268 keys each. The new
stylesheet is 1,939 bytes against the 4 kB warning budget.

## HIS-107 · The policies a pharmacy manager could not reach · 2026-09-22

- **The block said every policy was endpoint-only; that was wrong, and checking shrank the task.**
  Already editable and left untouched: lot selection and reservation, label templates, high-alert and
  look-alike governance, patient-parameter freshness, decision support, routing, substitution,
  credentials, governance, and antimicrobial thresholds (edited inline on the stewardship worklist).
  My own first pass wrongly reported patient parameters as missing — it has a full editor, and I
  corrected that rather than build a second one that could disagree with it.
- **Four policies genuinely had no editor**, and one of them had no HTTP surface at all:
  - **Return eligibility** (§28) — the query and command have existed since HIS-093 with **no
    controller route**, so the rule deciding whether a dispensed dose may go back on the shelf was
    settable only by someone who could write to the database. `GET`/`PUT /pharmacy/returns/policy`
    now exist.
  - **Pharmaceutical acceptance** (§11) — endpoints and service methods existed; no page used them.
  - **Counselling** (§31) — the app could read the policy and had no way to change it.
  - **Outpatient dispensing** (§30) — the page read the policy to drive its behaviour and never
    offered to edit it.
- **Two pages, grouped by the question a manager is actually asking** rather than by which team built
  what. *Receiving and returns*: what a delivery must bring before pharmacy accepts it, and what lets
  a dose back on the shelf. *At the counter*: what must happen before a patient walks away, and what
  a prescription may be refilled against.
- **A "Pharmacy settings" hub that owns nothing.** Every card routes to the page that does the work,
  so no policy grows a second editor that could disagree with the first. Cards a user has no grant
  for are hidden rather than shown disabled, and a group whose cards are all hidden does not render
  its heading.
- **Each page shows where the value in force came from** — this facility's own row, the enterprise
  default, or the built-in fallback — which is the provenance the dispensing-policies page
  established and the thing a manager needs before diverging from a default.
- **Saves send the whole policy, never a patch.** The commands replace, so a partial send would
  silently drop the classes a pharmacy had already turned on; there is a test for that on both pages.
  The acceptance scope is read back and returned unchanged, so editing the evidence rules cannot
  re-scope the policy as a side effect.
- **Audit was already complete and nothing was added.** All nine policy save commands already carry
  `IAuditableAction`, so the block's third item was satisfied before this task started.
- **Cold-chain settings are NOT built, and not because they were missed.** The amendment expected a
  thresholds page, but there is no cold-chain policy in the domain at all — only excursion reviews
  and decisions. Building one means designing a new policy aggregate (thresholds, excursion rules,
  transit allowance), which is a backend feature in its own right and not something to invent inside
  a frontend task. Recorded for the owner rather than guessed at.

Backend: `Controllers/Pharmacy/PharmacyReturnsController.cs` — the two missing routes, and nothing
else.

Frontend: new `settings/pharmacy-settings.page.{ts,scss}`, `settings/receiving-policies.page.{ts,scss}`,
`settings/counter-policies.page.{ts,scss}`, `settings/settings-policies.spec.ts`;
`pickup/pickup.service.ts` (+`saveCounselingPolicy`), `queue/queue.service.ts` and `queue/queue.models.ts`
(the return-eligibility policy), `app.routes.ts`, `shared/pharmacy-nav.component.ts`, en/ar i18n.

Verified: `npx nx run-many -t lint test build -p his-pharmacy --configuration=production` green —
lint clean, **112 specs** (was 105), production build green, en/ar parity at 2,242 keys each. The
three new stylesheets are 944–1,076 bytes against the 4 kB warning budget.

## HIS-106 · A dispense line can draw on more than one lot · 2026-09-22

- **What was wrong.** A line drew from exactly one lot, so 30 tablets with 20 in the soonest-expiring
  lot and 10 in the next was refused outright. The pharmacist's options were to split the line by
  hand or to reach past the oldest stock and break FEFO. Neither is what a pharmacy does with a short
  lot.
- **The allocator is deliberately dull.** Take from the lots in the order the policy already ranked
  them, as much from each as it has, until the quantity is met. FEFO is not re-decided here — the
  ranking arrives carrying the facility's lot-selection policy, its shelf-life margin and its
  eligibility blocks, and the allocator only respects that order.
- **A shortfall is reported, never a partial fill.** The refusal carries the numbers, because
  "3 short of 30 across 2 lots" tells a pharmacist whether to wait for a delivery and "insufficient
  stock" does not. Handing back the partial shares as a success is the one thing it must not do: a
  line that quietly dispenses 27 of 30 is a missed dose nobody was told about.
- **A named lot is not topped up from the next one** — naming a lot is asking for that stock
  specifically, and the pharmacist would not expect two lots in the bag. It is also **not** refused
  early: that path belongs to Inventory, and HIS-075 settled it. The refusal comes back as
  `Stock.InsufficientStock`, the dispense is recorded pending with the reason, and "Retry issue"
  re-sends it when stock arrives. An earlier draft of this task refused up front and broke four tests
  that exist to protect exactly that; the code now says so where somebody would be tempted again.
- **One Inventory movement per lot, each with its own idempotency key** (`<lineKey>-L<rank>`). The
  ledger never records a blended issue: a recall has to be able to say how much of *this* lot a
  patient received, and an issue that averaged two lots cannot answer that. Per-lot keys mean a
  retried finalize reconciles lot by lot instead of seeing one key already used and skipping the rest.
- **Recall exposure was wrong in two directions and is now right.** It read the line's own lot
  column, so a recall on a line's *second* lot found nothing at all, and a recall on its first claimed
  the whole line quantity had been exposed. It now reads the allocations and apportions the quantity
  into the units the line was dispensed in. **Cold-chain exposure had the same blind spot** and would
  have told a ward that excursed stock was never given out.
- **The migration backfills every existing line**, and that is not optional. Exposure is now read from
  the allocations, and every dispense line already in a database has none — so without the backfill a
  recall run the day after this deploys would trace nothing at all, with every dose ever dispensed
  looking untraceable. One row per existing line that has a lot, rank 1, carrying the line's own
  snapshot and its movement.
- **The line keeps its lot columns as the primary lot's snapshot**, so the readers not swept here
  (controlled register, returns, dashboard, acceptance, cycle fill) still see a real lot rather than a
  null. That is a deliberate partial answer for multi-lot lines and it is recorded as such, not
  presented as a finished sweep.

Backend: new `Domain/Entities/Pharmacy/LotAllocation.cs` (the entity, `LotAllocator`, and the
candidate/share/result records); `Domain/Entities/Pharmacy/DispenseLine.cs` (`Allocations`,
`AllocateLots`, `DrewFromSeveralLots`); `Features/Pharmacy/Dispensing/DispenseFeature.cs` (the
decision carries a split, one issue per lot, the stamper covers allocations);
`Features/Pharmacy/Recalls/RecallFollowUpFeature.cs` and `Features/Pharmacy/ColdChain/ColdChainFeature.cs`
(exposure through allocations); `Configurations/Pharmacy/PharmacyDispensingConfigurations.cs`,
`IApplicationDbContext`, `ApplicationDbContext`. Migration
`20260922043226_AddDispenseLotAllocations`, with the backfill.

Tests: `LotSelectionTests` gains the allocator's arithmetic, the spread across two lots with a
movement each, the shortfall refusal that issues nothing, and the named-short-lot case that waits for
stock; `ShortageAndRecallPipelineTests` gains a recall on the lot the line does **not** carry on its
own column, asserting ten of the thirty doses are traced and not all thirty; `ColdChainTests`'
fixture now writes the allocation alongside the line it fabricates.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`--filter "FullyQualifiedName~LotSelection|FullyQualifiedName~FinalizeDispense"` 13/13,
`~ShortageAndRecall|~RecallClosure` 23/23 against real PostgreSQL 18, and the whole
`GreenLand.Application.Tests` suite 2694/2695 — the one failure is
`ClinicalReference.VisitReasonSeed_CoversEveryDepartment`, pre-existing since HIS-029.

## HIS-135 · The migration budget now protects the compiler instead of a habit · 2026-09-22

- **The budget is 600,000 lines, up from 200,000**, and it is derived from three measured numbers
  rather than chosen for being round:

  | Number | What it is |
  |---|---|
  | **4.06 M lines** | where this actually broke — 188 migrations, Roslyn past 3 GB, `csc` OOM-killed on every deploy (HIS-060). The ceiling; everything else is margin. |
  | **48,989 lines per migration** | measured on HIS-105's, not estimated: 48,880 of it the Designer file (a full copy of the model) plus 109 of actual schema change. |
  | **~8 migrations of headroom** | 600,000 less the 183,653 the folder holds today, over that cost. Fewer later, because each Designer copy is bigger than the last. |

- **600,000 sits 6.8× below the point where the compiler died**, so the margin is real, and a squash
  becomes routine maintenance roughly twice a year instead of an incident every second task.
- **200,000 was not wrong when it was chosen** — the baseline was 117 k and a migration cost about
  2 k lines, so it meant a comfortable year. At ~49 k a migration it had come to mean *one*: HIS-105
  took the folder to 183,653 and the next migration would have tripped the guard.
- **Why that matters more than the inconvenience.** A guard that fires every other task is one people
  learn to work around, and that is not hypothetical here — the last one sat failing, unrun behind a
  narrow `--filter`, for thirty tasks. Re-deriving the threshold from the thing it protects is what
  keeps it meaning something.
- **The guard is not weakened in any other way.** It still fails the test run, it still names the
  count and the file total, and it is still in the standing-guards CI step that HIS-134 added. Its
  message now says what tripping it means: **"a routine squash is becoming due, not a fault"** —
  with the recipe, which has been run twice.
- **What must not happen next time**, written into both the test and the doc: raising the number again
  without re-deriving it from the compile ceiling. That is the one response that throws the
  protection away, and it is why the three numbers above are recorded where the constant is rather
  than in a commit message nobody will find.

Backend: `tests/.../Common/Persistence/MigrationBaselineTests.cs` (the constant and its reasoning, and
the failure message), `docs/backend/Shared/migrations.md` ("Where 600,000 comes from", and the
per-migration cost where a reader adding a migration will see it). No source change, no migration,
no schema change.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `MigrationBaselineTests` 13/13 against
real PostgreSQL 18, and the whole `GreenLand.Application.Tests` suite — the number is in
`.control/LOG.md`. The whole suite rather than the task's own filter, because HIS-134 wrote that rule
down and a one-constant change is exactly the kind of edit that invites an exception to it.

## HIS-105 · The per-day dose limit stops being decorative · 2026-09-22

- **What was wrong.** HIS-088 built the paediatric dose check — dose per kg, the day's total per kg,
  and an absolute ceiling — and the middle one could never fire. The day's total needs to know how
  many administrations a day, and frequency reached pharmacy as text: "BD", "Q8H", "as needed". The
  limit sat in the code looking enforced.
- **What was already there, and what was not.** `MedicationOrder.FrequencyItemId` already pointed at
  the frequency catalogue, with the text kept beside it as a snapshot. What was missing was meaning:
  `ClinicalCatalogItem` is the generic row for every clinical coded list and carries no dosing
  fields at all, so "TID" told a dose check nothing.
- **A `FrequencyDefinition` beside the catalogue item, not fields on it.** That row is shared by
  routes, dose units, cancellation reasons and a dozen more lists; "administrations per cycle" is
  meaningless for all of them but one. Columns there would be null for every other catalogue and
  would invite the next one to add its own. One definition per item, uniquely keyed so "what does BID
  mean" cannot have two answers.
- **Administrations per cycle, per cycle hours — not "times per day".** It is the only shape the
  seeded catalogue fits without a special case: `TID` is 3 per 24 h and `Q8H` is 1 per 8 h (the same
  arithmetic, and a pharmacist means different things by them), while `WEEKLY` is 1 per 168 h, which
  no times-per-day integer holds.
- **So the check now takes a decimal, and that matters more than it sounds.** A weekly order is a
  seventh of a day's worth. Rounding it up to 1 would overstate the daily total sevenfold — "safe"
  and wrong, because a limit that fires on every methotrexate order is a limit nobody reads.
- **Pharmacy carries the item, not only its text.** `PharmacyOrder.FrequencyItemId` is new and the
  intake fills it, so a dose check resolves semantics instead of re-parsing a string. A changed
  frequency *item* is now a clinically significant amendment in its own right: the text can stay the
  same while the coded meaning changes.
- **An order whose frequency cannot be read is neither refused nor waved through.** It reports
  `CannotEvaluate` — the outcome HIS-088 already had for "a limit with no input to check it against"
  — and appears on a new report. **Assuming "once daily" was the one option that could hurt somebody:
  it turns a missing check into a passing one.** Prescribing was not made stricter either; requiring a
  catalogue item would have stopped prescribers working on the morning this deploys.
- **The report names three causes, because each is a different person's job.** No catalogue item (the
  prescribing screen or the EMR feed), no definition (an administrator, once, and every order citing
  that item becomes checkable), and as-needed with no ceiling (a clinical decision, since the safe
  maximum depends on the medicine).
- **Two of the twelve seeded frequencies are deliberately left undefined**, and that is the honest
  answer rather than a gap. `AC` ("before meals") is three times a day in a hospital serving three
  meals and twice in one serving two — the number belongs to the facility, not to a seeder. `PRN` has
  no ceiling for the same kind of reason. Both show up on the report until somebody who knows fills
  them in, which is what the report is for.
- **A test of my own from an hour earlier had to be corrected.** HIS-134's baseline tests asserted the
  migration history is *exactly* the baseline with nothing pending — true only in the window between
  a squash and the next migration, and this task added one. They now assert against every migration
  in the assembly, and the sharper claim: pending after adopting a baseline must be **only** what came
  after it, so the baseline's own `CREATE TABLE`s are never queued against a schema that has them.
  A `~Frequency|~DoseCalculation` filter would never have run them; the whole-suite rule HIS-134 wrote
  down caught it on its first outing.

Backend: new `Domain/Entities/Emr/FrequencyDefinition.cs`, new
`Features/Pharmacy/DoseSafety/UnmappedFrequencyFeature.cs`; `Domain/Entities/Pharmacy/PharmacyOrder.cs`
(+`FrequencyItemId`), `Domain/Entities/Pharmacy/DoseCalculation.cs` (`dosesPerDay` widened to decimal),
`Features/Pharmacy/DoseSafety/DoseCalculationFeature.cs` (resolves the day's administrations from the
catalogue; an explicit figure still overrides), `Features/Pharmacy/Orders/PharmacyOrderIntake.cs`,
`Configurations/Emr/ClinicalReferenceConfigurations.cs`, `Configurations/Pharmacy/PharmacyDispensingConfigurations.cs`,
`Seed/ClinicalReferenceSeeder.cs` (ten of the twelve frequencies defined), `IApplicationDbContext`,
`ApplicationDbContext`. Migration `20260922...AddFrequencyDefinitions`.

Tests: new `Features/Pharmacy/FrequencyDefinitionTests.cs` (11) — the arithmetic where a wrong answer
would come from, the per-day limit firing on four times a day and not on twice, the three
unevaluable cases, and the report naming each cause; `MigrationBaselineTests` generalised off "the
baseline is the only migration".

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`--filter "FullyQualifiedName~Frequency|FullyQualifiedName~DoseCalculation"` 23/23, and the whole
`GreenLand.Application.Tests` suite 2688/2689 — the one failure is
`ClinicalReference.VisitReasonSeed_CoversEveryDepartment`, pre-existing since HIS-029.

## HIS-134 · The migration history is squashed again, and this time the guard is somewhere that runs · 2026-09-22

- **What was wrong.** HIS-060 squashed 188 migrations into one baseline because the compiler needed
  more than 3 GB and the production box OOM-killed `csc` on every deploy. Phase 15's 29 migrations
  put the folder back to **1,454,829 lines across 61 files** against a 200,000 budget, and
  `MigrationBaselineTests` was **5 of 9 failing** — including the four that assert an old database can
  still adopt the baseline. It had been failing for **thirty tasks**.
- **Why nobody saw it, which is the more useful half.** Every worker task verified with a narrow
  `--filter`, and CI's own backend step is filtered to `~Inventory` — `MigrationBaselineTests` lives
  in `Common.Persistence`, so **nothing ran it on a push either**. The guard worked perfectly and was
  never invoked.
- **The fix: a second baseline, `20260922012142_Baseline2`.** The folder is back to **134,550 lines
  across 3 files**. The chain is now two links, and each keeps its own three artefacts forever,
  because together they are the only path from an old database to the current one: an id list, an
  idempotent catch-up script generated *before* the migrations were deleted, and an adopt script that
  swaps that history for one baseline row.
- **Five database states, and what each does on the next deploy.** Fresh: all four scripts do
  nothing and the API's `Migrate()` applies Baseline-2. Mid-legacy: catch up, adopt Baseline-1, catch
  up Phase 15, adopt Baseline-2. At Baseline-1 (what a box deployed during Phase 15 is at): the first
  two are no-ops, the last two carry it over. Mid-Phase-15: only the missing Phase 15 migrations,
  then adopt. Fully migrated: 30 history rows become one. Both adopt scripts refuse a history that
  has not reached their last retired id — a half-migrated database must not be told it is complete.
- **A squash silently drops whatever the model cannot express, and it nearly did.** A new baseline is
  generated from the model, so the six `pg_trgm` GIN indexes that HIS-071 created with raw SQL
  (`gin_trgm_ops` on `lower(name)` — an expression index EF cannot model) were simply **not in it**.
  Nothing would have failed: the medication picker's `lower(name) LIKE '%term%'` would have quietly
  become a sequential scan of the whole catalogue. They are hand-added to `Baseline2.Up()` with a
  comment saying why, and the schema-equivalence test is what caught them. The data-only raw SQL in
  the same migration is deliberately *not* carried over: it backfills rows a fresh database has none of.
- **The prevention, which the task rightly called as important as the fix.** A new CI step runs the
  **standing guards** — the tests that exist to catch drift rather than to describe a feature, so
  exactly the ones a feature-shaped filter misses: migration baseline, workflow runner, export column
  maps, concurrency tokens, outbox-in-transaction, child-insert. **36 tests, 1 m 44 s.** It would have
  caught this on the first Phase 15 push. The documented standing rule for a task's own evidence is
  now the whole `GreenLand.Application.Tests` run, with the measured cost (29–33 min for ~2,675
  tests) stated so the trade-off is visible rather than assumed.
- **One thing the owner has to decide, and it is not hidden in a test constant.** Baseline-2 is
  134,550 lines and the model has grown enough that each new migration's Designer file is a full
  ~45 k copy — so the 200,000 budget now buys **one** migration, not the year HIS-060's note claimed.
  Either squashes become scheduled maintenance, or the budget is re-derived from the compile-memory
  ceiling it actually protects (4.06 M lines was the OOM point; 600 k–1 M would keep a real margin).
  The budget was **not** quietly raised: doing that is the one answer that throws the protection away.

Backend: retired 30 migrations into new `Migrations/20260922012142_Baseline2.cs` (+ Designer,
snapshot); new `deploy/baseline-1-migration-ids.txt`, `deploy/migrate-baseline-1-idempotent.sql`,
`deploy/adopt-baseline-2.sql`; `.github/workflows/deploy.yml` (uploads and applies all four scripts in
order, with the ordering dependency written down); `.github/workflows/ci.yml` (the standing-guards
step); `docs/backend/Shared/migrations.md` rewritten for a two-link chain.

Tests: `MigrationBaselineTests` **9 → 13**, generalised from one baseline to a chain — new
`RetiredIdList_…`, `RetiredScript_…`, `SecondAdoptScript_UsesTheSameConstants_…` and
`SecondAdoptScript_OnADatabaseMidPhase15_DoesNothing_UntilTheRetiredScriptCatchesItUp`; the
schema-equivalence test now diffs Baseline-2 against a database carried along the **entire** chain of
217 retired migrations.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`MigrationBaselineTests` **13/13 against real PostgreSQL 18**, standing-guards filter 36/36, and the
whole `GreenLand.Application.Tests` suite — the number is in `.control/LOG.md`.

## HIS-104 · A lost line now fails loudly instead of quietly · 2026-09-22

- **The defect, stated once.** Every entity here assigns its own Id in its factory method. EF decides
  the state of an entity it finds through a navigation by looking at whether the key is set, so a
  **new** child handed to a parent the tracker **already holds** is inferred `Modified`: the INSERT
  goes out as an UPDATE of a row nobody wrote. Zero rows affected, reported as
  `DbUpdateConcurrencyException` — blaming a collision that never happened, which is why it gets
  misdiagnosed as locking — and the child is simply lost.
- **Why it kept coming back.** The create path is correct and always was: a parent that is itself
  `Added` cascades `Added` to its whole graph, and that is the path every feature has a test for.
  Only the **second visit** to an aggregate is broken. HIS-079 found the first one when every kit
  refill was broken; five more were found and fixed one at a time since.
- **Four more were found, and all four were untested.** Adding a line to a shipping notice that
  already exists, adding a component to a kit, adding a version to a procedure template and adding a
  BOM line to that version. Nothing in the suite touched any of them, which is exactly how they
  survived. All four now have one.
- **It is now loud.** `ChildInsertGuardInterceptor` refuses the save and names the rows. It is
  registered **first** of the four save interceptors, so it sees the change tracker as the handler
  left it and refuses a phantom row before the audit interceptor stamps it and rotates a token on it
  and before the outbox stages a message announcing a change that will not happen.
- **The evidence is gathered where it exists.** By the time any interceptor runs, a `Modified` entry
  looks the same whether it was loaded and edited or conjured out of a navigation. So the context
  subscribes to `ChangeTracker.Tracked`, the one moment EF says whether an entity came from a query.
  Suspicion is banked, not acted on, until `SavingChanges` — a handler that fixes the state
  afterwards answers it.
- **Telling it apart from an ordinary update was the hard part.** Specifications read `AsNoTracking`
  by default, so `GenericRepository.Update` attaches a detached aggregate — root and existing
  children alike — as `Modified`, none of it read by this context. Condemning that would condemn every
  ordinary update in the codebase. The distinguishing fact is the **parent**: the defect is a child
  handed to a parent *this context loaded*, so a row is refused only when it is the child end of a
  collection navigation whose parent is tracked **and came from a query**. Under an attached root
  nothing is, and that graph is taken at the developer's word.
- **One case is left uncovered on purpose, and said so.** A genuinely new child added to a *detached*
  root: EF marks it `Modified` exactly as it marks that root's existing children, and nothing at save
  time tells them apart. Those call sites — Billing's bank reconciliation and budget handlers —
  already add the child to its own set by hand.
- **An ordering trap worth the comment it now carries.** `ChangeTracker.Entries()` is what *runs*
  change detection, and change detection is what tracks the child at all. Checking the suspect set
  before reading the entries finds it empty every time, and the guard sleeps through the exact case
  it exists for.
- **Four tests were doing it too**, seeding a row, clearing the tracker and attaching a detached copy.
  The final guard does not refuse that, but it is still a smell, and all four got shorter written the
  other way: put the entity in the state the test wants before the insert.
- **The coverage half asks the model, not a list.** `EveryChildEntityInTheModel_CanBeAddedToItsOwnSet`
  walks the EF model and fails when a child of a collection navigation has no `DbSet` — because
  `dbContext.<Set>.Add(child)` is the only fix available at a call site, and a child that has no set
  cannot be fixed at all. Following HIS-099's concurrency sweep, which caught fifteen tables a grep
  had missed. It passes today: 61 of 62 child types already have one, and the 62nd is `IDomainEvent`.

Backend: new `Persistence/Interceptors/ChildInsertGuard.cs` and
`Persistence/Interceptors/ChildInsertGuardInterceptor.cs`; `Persistence/ApplicationDbContext.cs`
(installs the watch), `Persistence/DependencyInjection.cs` (registers it first, with the reason),
`Infrastructure/Repositories/GenericRepository.cs` (names a deliberate detached update). Fixes in
`Features/Inventory/Asns/AsnFeature.cs`, `Features/Inventory/ProcedureTemplates/LogicalKitFeature.cs`
and `.../ProcedureTemplateFeature.cs`. New `docs/backend/Shared/ef-tracking.md`. No migration: this
changes which statement EF emits, not the schema.

Tests: new `Features/Shared/EfChildInsertTrackingTests.cs`; regression tests in
`Features/Inventory/Asns/AsnFeatureTests.cs` and
`Features/Inventory/ProcedureTemplates/ProcedureDemandTests.cs`; detached updates rewritten in
`LoginCommandHandlerTests`, `ListPurchaseOrdersQueryHandlerTests`,
`SendContractForSignatureCommandHandlerTests` and `CreateOffboardingCaseCommandHandlerTests`; both test fixtures arm the guard, so every existing
aggregate-family test — kit components, floor-stock lines, cold-chain review lots, controlled-register
entries, dispense lines, dose calculations — now runs as a child-insert test as well.

## HIS-103 · The label template finally decides what the label says · 2026-09-22

- **HIS-081 built the template and said so itself:** "a configured template validates and audits, it
  does not change what prints". A pharmacy could turn the counselling line off and watch it keep
  printing, because the dispense label query returned every field it could find and the screen laid
  them out in a fixed order.
- **There are two template tables and they now own different things.** Inventory's `LabelTemplate`
  owns the **stock**: geometry and symbology, because that table also prints shelf labels and is what
  the printer is configured against. Pharmacy's `PharmacyLabelTemplate` owns the **content**: which
  blocks a label of this class carries and which language leads. They are **not merged** — a shelf
  label has no patient and a patient label has no bin location — and the split is written into the
  handler's own documentation so the next person does not merge them by accident.
- **The class follows the medicine, not the person printing.** Hazardous from the concept or the
  compounding formula, IV admixture and compounded from the compounding order, controlled from the
  concept, outpatient from the prescription. A cytotoxic dose gets a hazardous label whoever presses
  the button.
- **The renderer is a pure function**, so the rules are assertions about text rather than about a
  printer driver: blocks render in a stable order however the switches were toggled, a block with
  nothing to say is left off (a "Lot:" with nothing beside it reads as a missing lot), the hazard
  warning prints only for something actually hazardous (crying wolf on an ordinary label is its own
  harm), and Arabic-first puts the Arabic line first while the MRN — which is not a language — stays
  last either way.
- **The fallback is a decision, not an accident.** No pharmacy template for a class renders every
  block the data supports, exactly as the query did before, and says so on the label DTO
  (`UsedFallback`).
- **An honest adjustment to the task's own test list.** The block asks for a test that an unapproved
  or incomplete template never renders. Writing it showed the entity already closes that from both
  ends: `Create` seeds the class's mandatory set and `Update` refuses to drop any of it, so **no
  template the API can produce can fail the check**. Rather than fake a broken one through reflection,
  the test asserts that invariant across all seven classes. The render-time check stays for the one
  case it genuinely guards — a row written before the rule, or a class whose mandatory set grows
  later — and the query refuses to print rather than dropping the block quietly.
- **The screen prints the blocks.** `dispense-labels.page.ts` renders `label.blocks` instead of the
  fixed HIS-053 layout, right-to-left when the template leads in Arabic. The high-alert, LASA and
  controlled markers stay unconditional: they are not template blocks, and a high-alert flag is not a
  formatting preference.

Backend: new `Features/Pharmacy/Labels/PharmacyLabelRenderer.cs` (`LabelContent`,
`RenderedLabelBlockDto`, the render and the mandatory-block check);
`Features/Pharmacy/Dispensing/DispenseLabelFeature.cs` (resolves the pharmacy template per class and
facility, derives the class, renders, and refuses on a missing mandatory block); new
`tests/.../PharmacyLabelRenderTests.cs`. No migration — the template and the resolver already existed.

Frontend: `queue/queue.models.ts` (the rendered blocks, class and language order),
`queue/dispense-labels.page.{ts,scss}`.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`dotnet test --filter "FullyQualifiedName~Label"` 35/35, the whole `~Pharmacy` suite 523/523, and
`nx run-many -t lint test build -p his-pharmacy --configuration=production` green (105 specs).

## HIS-100 · The §46 report set, audited against the spec rather than against the task · 2026-09-22

This was an audit, and most of what the task asked for already existed. What follows is what was
actually found and what was actually added.

- **§46.1 operational: eight tiles of nine were already there.** The missing one is **near-expiry and
  recalled/quarantined lots**, now on the dashboard and scoped to the pharmacy's own shelves — a
  shortage tile says what cannot be given; this says what is about to be lost. Ninety days ahead:
  long enough to move stock to a ward that will use it, short enough that the tile is not
  permanently lit.
- **§46.2 safety: six figures of eight.** **Medication reconciliation completion** is now reported —
  HIS-095 made it measurable five tasks ago and nothing surfaced it — as a rate that is **null rather
  than zero** when there is nothing to reconcile, for the same reason the intervention acceptance
  rate is. The eighth, near-miss/medication-error references, **has no source**: pharmacy owns no
  such record type, so nothing was invented for it.
- **§46.3 consumption was already served** by `GetConsumptionReportQuery`. Its two gaps stay open and
  were already reasoned about: waste *value* needs prices (§41, not pharmacy's), and stock cover in
  days needs Inventory's consumption rate and lead time.
- **§46.4: two reports genuinely did not exist.** The **dispense register** — every line that left
  over a period, with lot, patient and who dispensed it — and **returns, waste and destruction**,
  which keeps restocked and wasted apart rather than netting them, because netting is how a waste
  figure disappears. The **narcotic register is the dispense register narrowed to controlled lines**,
  not a second report that could disagree with the first.
- **Nine §46.4 reports existed as screens and were never in the hub's catalogue** — the medication
  master, formulary and restrictions, antimicrobial utilisation, compounding batches, patient
  medication history and near-expiry stock among them. Registered.
- **The localised export was not the gap anybody expected.** `CsvExportResultFilter` has always
  accepted `/pharmacy/` paths, writes UTF-8 with a BOM so Excel reads Arabic, and audits every
  export. But it writes headers from an **export column map**, and **no pharmacy DTO has one**; it
  also only unwraps a list or a paged result, and both new registers answer an envelope (totals plus
  rows). So an export path on a pharmacy report would render a button that hands somebody an
  English-headed or empty file. **The paths stay null**, the existing `ExportColumnMapGuardTests`
  caught the attempt, and a new test says plainly what has to be built first: pharmacy export maps,
  bilingual labels, and list-shaped endpoints.
- **The implementation plan is updated** with phase 15 (HIS-071…100), the patterns worth carrying
  into phase 16 — static gates, permissive defaults, the two exceptions where the loose behaviour was
  a hole — and the two findings that changed what tasks could be: there is **no patient coverage or
  prior-authorization model anywhere in this codebase**, and there were **never per-feature inboxes**.

Backend: `Features/Pharmacy/Analytics/PharmacyDashboardFeature.cs` (the two missing figures);
new `Features/Pharmacy/Analytics/PharmacyRegistersFeature.cs` (the dispense register and the disposal
report, with `DisposalKind`); `Features/Reports/ReportsHub.cs` (nine new catalogue entries);
`API/Controllers/Pharmacy/PharmacyAnalyticsController.cs`; new
`tests/.../PharmacyReportQueryShapeTests.cs`. No migration — every figure is computed from records
that already exist.

Frontend: `his-pharmacy/src/app/analytics/analytics.models.ts`,
`dashboard/pharmacy-dashboard.page.ts`, `public/i18n/{en,ar}.json`.

Docs: `docs/backend/Pharmacy/PHARMACY_IMPLEMENTATION_PLAN.md` — phase table, a phase-15 section, and
a rewritten "what the next phases have to establish".

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`dotnet test --filter "FullyQualifiedName~PharmacyAnalytics|FullyQualifiedName~ReportQueryShape|FullyQualifiedName~Report"`
252/252, the whole `~Pharmacy` suite 513/513, and `nx run-many -t lint test build -p his-pharmacy
--configuration=production` green (105 specs).

## HIS-099 · Nobody checks their own work, nobody reads a chart unwatched, and every table can say it changed · 2026-09-22

- **Writing the segregation-of-duties matrix as a test found two pairs nothing enforced.** A
  pharmacist could approve the authorization request they raised, and the person whose count
  produced a controlled-drug variance could close its own discrepancy. Both are now refused in the
  domain — the second by threading the counter's id through from the reconciliation — and the test
  asserts all five pairs the spec names: preparer ≠ releaser, custodian ≠ collection witness,
  destroyer ≠ destruction witness, requester ≠ approver, counter ≠ investigator.
- **Two existing tests broke on those rules, and their fixtures were what was wrong.** Both used one
  person for every role. A hospital has a second person; the fixtures now do too. Named here because
  **a deployment where one account raises and approves its own restricted-antimicrobial request will
  start being refused** — which is the point.
- **The concurrency sweep found more than a grep would.** Three configurations were missing
  `IsConcurrencyToken` (all three added in HIS-095, HIS-097 and HIS-098 — my own), and a reflection
  guard over the EF model found **fifteen more tables**, mostly child rows. All eighteen carry a
  token now. The guard is a test rather than a list, because a list goes stale the moment somebody
  adds a table — which is exactly how those three got missed. No migration: a concurrency token
  changes the WHERE clause EF writes, not the schema.
- **Break-glass, with the three things that make it work.** A reason typed at the moment and long
  enough to read back; a four-hour window, because a break-glass that does not expire is a
  permission; and a review list, because an access log nobody reads permits everything. Nobody
  reviews their own, and any verdict other than "appropriate" needs words somebody can act on.
- **The trigger is a working relationship, not a facility boundary.** Break-glass is required for a
  patient with **no pharmacy order at all** — a pharmacist covering another site at night is doing
  their job, and a pharmacist opening the chart of somebody pharmacy has never dispensed for is the
  case worth asking about. It is wired into the patient medication profile, so the rule bites where
  the reading happens.
- **The task's inbox premise was out of date, and nothing was built for it.** There are no
  per-feature inboxes to fold together: one shared `inbox.InboxMessages` table and one `IInboxGuard`
  already serve every pharmacy subscription (`emr`, `hr`, `workflow`), keyed by message id and
  source. What was missing was visibility, which the diagnostics page now gives: what each source has
  sent and when it was last heard from, beside the outbox's pending, failed and delivered counts —
  scoped to pharmacy's own event types, because a pharmacist wants to know whether their charges
  reached Billing, not how payroll is going.
- **A live bug from HIS-096, fixed in passing.** The recalls page referenced `common.remove`, which
  did not exist, so the button rendered a raw translation key. Added, with `common.error`.
- **What is not built.** The 409 contract: `GlobalExceptionHandler` already turns a
  `DbUpdateConcurrencyException` into a 409 and the tokens now make it reachable everywhere, but
  nothing proves it under parallel load — that is HIS-128's proof layer, which this task's sweep was
  narrowed to feed. Audit export controls are not built (there is no pharmacy audit export to gate).
  The break-glass dialog is not on the patient profile screen: the gate returns the refusal and the
  command exists, so opening one is an API call today.

Backend: new `Domain/Entities/Pharmacy/PharmacyBreakGlassAccess.cs` (entity, outcome enum and the
`BreakGlassRules` pure functions); `Domain/Entities/Pharmacy/ControlledDrugDiscrepancy.cs` and
`PharmacyAuthorizationRequest.cs` (the two new SoD rules); new
`Application/Features/Pharmacy/Governance/PharmacyGovernanceFeature.cs` (the break-glass gate, the
open/review commands, the review list and the diagnostics query);
`Features/Pharmacy/PatientProfile/PatientMedicationProfileFeature.cs` (the gate at the reading);
`Features/Pharmacy/ControlledDrugs/ControlledDrugFeature.cs`; eighteen EF configurations across the
pharmacy schema; new `Persistence/Configurations/Pharmacy/PharmacyBreakGlassAccessConfiguration.cs`;
`Persistence/Seed/IdentitySeeder.cs` (`pharmacy:break-glass:review`, `pharmacy:diagnostics:read`);
new `API/Controllers/Pharmacy/PharmacyGovernanceController.cs`; new
`tests/.../PharmacySegregationOfDutiesTests.cs` and `PharmacyBreakGlassTests.cs`. Migration
`20260921212914_AddPharmacyBreakGlass`.

Frontend: new `his-pharmacy/src/app/governance/*` (models with the review and health rules mirrored,
service, page, spec); `shared/pharmacy-nav.component.ts`, `app.routes.ts`,
`public/i18n/{en,ar}.json`.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`dotnet test --filter "FullyQualifiedName~SegregationOfDuties|FullyQualifiedName~BreakGlass|FullyQualifiedName~PharmacyInbox|FullyQualifiedName~Diagnostics"`
15/15, the whole `~Pharmacy` suite 506/506, and `nx run-many -t lint test build -p his-pharmacy
--configuration=production` green (105 specs).

## HIS-098 · A licence, not a job title, is what makes dispensing lawful · 2026-09-22

- **Permissions never asked whether the person still held a licence.** HR has known all along —
  `Credential`, its category and its verification status — and pharmacy never looked. Verification and
  dispensing now check, at the moment of the act rather than at login, because a licence can expire
  between the two.
- **The date beats the status nobody updated.** A licence marked Verified whose expiry passed last
  week does not permit work. That case — the record HR has not touched since it lapsed — is the one
  this gate exists for.
- **Effective-dated, so a late notice still covers the lapse.** An expiry event that arrives three
  days after the expiry raises a suspension dated from the **expiry**, not from the day the message
  was processed. The alternative quietly blesses three days of work nobody was licensed for.
- **Expiring is a warning, not a block.** Stopping a pharmacist a month before their licence runs out
  is its own kind of harm. The board shows the month; the gate lets them work.
- **Two things deliberately do not block.** A user with no HR employee record, and an employee with
  no licence on file. Pharmacy does not own the employment register, and refusing everybody HR has
  not linked yet would stop the pharmacy working on the morning this deploys. Both appear on the
  credentials board, so the gap gets closed rather than hidden.
- **Only a licence gates.** A degree and a BLS card are real credentials and neither is what makes
  dispensing lawful, so only `ProfessionalLicense` is consulted.
- **A suspension is lifted with a reason, and a bad licence is not lifted here at all** — that is
  fixed in HR. A block removed with no explanation is the audit question nobody can answer a year later.
- **The other half of this task was not built, and that is the finding.** §41 asks for payer
  authorization status on the order. **There is no patient coverage, payer, claim or prior-authorization
  model anywhere in this codebase** — verified by search, not assumed: Billing's 74 entities are a
  general ledger (Account, Accrual, Bank\*, Budget…), and the only `Insurance*` entities in the whole
  domain are HR's `InsuranceEnrollment`, `InsurancePlan` and `InsuranceProvider`, which are **employee
  benefits** — the hospital's staff health cover. Putting those on a patient's pharmacy order would be
  wrong and a privacy breach. So nothing ships for it: no placeholder field, no "authorization:
  unknown" badge, no stub entity. A screen that shows an authorization status the system cannot know
  is worse than one that does not mention authorization. The missing model is a module, not a task.

Backend: new `Domain/Entities/Pharmacy/PharmacyCredentialGate.cs` (`PharmacyPermissionSuspension`,
`PharmacySuspensionReason`, and the `PharmacyCredentialRules` pure functions); new
`Application/Features/Pharmacy/Credentials/PharmacyCredentialFeature.cs` (the gate, the board, the
two HR event handlers, suspend and lift); `Features/Pharmacy/Verification/VerificationFeature.cs` and
`Dispensing/DispenseFeature.cs` (the gate at both acts); new
`Persistence/Configurations/Pharmacy/PharmacyPermissionSuspensionConfiguration.cs`;
`Persistence/Seed/IdentitySeeder.cs` (`pharmacy:credentials:read`, `pharmacy:credentials:govern`);
new `API/Controllers/Pharmacy/PharmacyCredentialsController.cs`; tests. Migration
`20260921205229_AddPharmacyCredentialGating`.

Frontend: new `his-pharmacy/src/app/credentials/*` (models with the board's three states, service,
page, spec); `shared/pharmacy-nav.component.ts`, `app.routes.ts`, `public/i18n/{en,ar}.json`.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`dotnet test --filter "FullyQualifiedName~BillingAuthorization|FullyQualifiedName~PharmacistCredential"`
13/13, the whole `~Pharmacy` suite 491/491, and `nx run-many -t lint test build -p his-pharmacy
--configuration=production` green (100 specs).

## HIS-097 · Substitution rules: what the hospital allows, and an agreement somebody actually gave · 2026-09-21

- **A behaviour change worth reading twice.** Naming a user in `SubstitutionApprovedByUserId` no
  longer satisfies "this substitution requires the prescriber's agreement". It never should have:
  whoever held the pharmacist's dispensing permission could put their own id there, so the gate
  proved nothing. The dispense now looks for a `SubstitutionAcknowledgement` the prescriber
  answered. **A deployment that relies on the old field will start being refused** until it raises
  the acknowledgement — and an existing test asserted the weak path, which was rewritten to the new
  flow rather than kept.
- **"Generics freely, therapeutic interchange never" is now writable.** It was not: the answer lived
  as one boolean on each alternative relationship, so a hospital could only hold that position by
  editing every row. A `SubstitutionRule` is per facility, per kind of swap, and scoped as narrowly
  as the hospital wants — the whole hospital, a therapeutic class, an interchange group, or one
  medicine. More specific wins, and a facility's own rule beats the enterprise's at the same scope.
- **Empty rules table, unchanged behaviour.** Where no rule covers a swap, the governed alternative
  row's own flag still decides. This ships into hospitals that have written nothing, and a policy
  that refused every substitution on the morning it deployed would be switched off by lunchtime.
  (The HIS-093 lesson, applied on purpose this time.)
- **Who approved the rule is on the rule.** A policy permitting one molecule to be swapped for
  another is a therapeutics-committee decision, and a table that cannot say who took it is a table
  nobody will defend at an inspection.
- **Declining says why.** "No" with no reason sends the pharmacist back to the same swap tomorrow,
  and the shortage that prompted it has not gone away.
- **The question reaches the prescriber**, through the clarification path (§16) that already feeds
  their task list — and answering the acknowledgement closes the clarification with it, so the
  prescriber does not find the same question twice.
- **`pharmacy:substitution:acknowledge` is held by no pharmacy role, deliberately.** It is the
  prescriber's act; the entire point of the record is that somebody outside pharmacy answered. It is
  on the intentionally-unassigned list with that reason.
- **The shortage board stops conflating two things.** "Has an alternative" and "has one anybody may
  dispense" are different: a hospital that forbids interchange for a class has no answer, and the
  board now says which of the three problems it is — nothing listed, everything listed also short,
  or the rules forbid what is left. Unresolved shortages sort first, because patients are waiting on
  those and nobody can act from the screen alone.
- **What is not built.** The ordered *product* is not recorded against the dispensed one, because a
  clinical order names a concept and not a product — the ordered-vs-dispensed relationship is
  preserved at the concept level, where it exists; the rules screen writes the hospital-wide rules
  and the narrower ones (class, group, concept) are API-level until their own records carry the
  control; nothing on the dispense screen raises the acknowledgement yet, so today it is requested
  through the API; and jurisdiction lists stay out of scope as the task says.

Backend: new `Domain/Entities/Pharmacy/SubstitutionPolicy.cs` (`SubstitutionRule`,
`SubstitutionAcknowledgement`, `SubstitutionDecision`, `SubstitutionRuleScope`, and the
`SubstitutionPolicy` rules); new `Application/Features/Pharmacy/Substitution/SubstitutionFeature.cs`
(the `SubstitutionGate`, rule CRUD, the request and decision commands, the waiting list);
`Features/Pharmacy/Dispensing/DispenseFeature.cs` (the gate replaces the trusted user id);
`Features/Pharmacy/Shortages/MedicationShortageFeature.cs` (eligible alternatives and unresolved);
new `Persistence/Configurations/Pharmacy/SubstitutionConfigurations.cs`;
`Persistence/Seed/IdentitySeeder.cs` (four permissions; acknowledge intentionally unassigned);
new `API/Controllers/Pharmacy/PharmacySubstitutionController.cs`; tests. Migration
`20260921202659_AddSubstitutionRules`.

Frontend: new `his-pharmacy/src/app/substitution/*` (models with the specificity and scope rules
mirrored, service, rules page, spec); `shortages/{shortage.models.ts,shortage-board.page.ts}`,
`shared/pharmacy-nav.component.ts`, `app.routes.ts`, `public/i18n/{en,ar}.json`.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`dotnet test --filter "FullyQualifiedName~Substitution|FullyQualifiedName~Shortage"` 45/45, the whole
`~Pharmacy` suite 478/478, and `nx run-many -t lint test build -p his-pharmacy
--configuration=production` green (97 specs).

## HIS-096 · Recall closure: a closed recall means every unit is accounted for · 2026-09-21

- **The word "closed" had no test behind it.** A recall could be closed while a ward still held four
  of the six ampoules it was sent. Closure is now refused while any follow-up is open *or* any
  distributed quantity is unaccounted for — and "not retrievable" counts as accounted, because the
  entity already refuses that outcome without an explanation.
- **Partial retrieval, which is the normal case.** A ward returns four of six and used the other two.
  The follow-up records what actually came back rather than all-or-nothing, and the balance counts
  the two that did not. Said without a figure, "returned" still means all of it — saying nothing and
  meaning "some" is how a recall closes with stock on a ward.
- **Two exposures nobody was chasing.** Kits on wards (HIS-079) and floor stock (HIS-078) both carry
  the lot and neither was on the list. A sealed kit is the easiest exposure to miss and the easiest
  to retrieve, which is exactly why it belongs there. A kit component already used up is *not*
  chased: a row nobody can close is a row nobody reads.
- **The ward, on every row.** A recall is chased ward by ward, because the person who can walk to the
  cupboard is a charge nurse and not a pharmacist. Dispensed doses take the patient's current ward;
  floor stock has no patient at all, so the ward is the whole of the traceability.
- **What was on the shelf, as its own number.** `QuantityBlocked` is what the recall says must not be
  used; `QuantityQuarantined` is what pharmacy found and physically took off the shelf, recorded by
  an explicit sweep through the Inventory gateway and accumulated across sweeps. A shortfall between
  them does not bar closure — the batch was usually issued before the notice arrived — but the
  closure note has to say so, and the command refuses an unexplained one.
- **Quarantine is a command, not a side effect.** It runs when a pharmacist runs it, over the
  warehouses pharmacy actually keeps stock in. A stock movement that happens invisibly on somebody
  else's shelf is one nobody can be asked about afterwards.
- **Acknowledgement is progress, not closure.** A recall whose follow-ups are merely acknowledged has
  not been reconciled, and the balance keeps saying so.
- **The traceability report** groups the exposure by how it left and by ward, unaccounted first —
  because the report is read to find what is still out there.
- **What is not built.** The quarantine sweep does not reach ward-held stock (Inventory's ward
  warehouses are not pharmacy's to move from a pharmacy screen); the evidence document is linked by
  attachment id and the screen still takes a reference string rather than offering HIS-092's upload;
  patient contact is a reference, not a contact record; and regulator reporting formats stay out of
  scope as the task says.

Backend: `Domain/Entities/Inventory/ProductRecall.cs` (+`QuantityQuarantined`,
`QuarantineTransactionId`, `RecordQuarantine`); `Domain/Entities/Pharmacy/RecallFollowUp.cs`
(+`RecallExposureKind`, ward, kit and floor-stock links, `RetrievedQuantity`, `UnaccountedQuantity`,
acknowledgement, attachment, partial retrieval in `Record`); `RecallFollowUpStatus.cs`
(+`RecallClosureRules`); `Application/Features/Pharmacy/Recalls/RecallFollowUpFeature.cs` (exposure in
the generator, the fuller balance, the acknowledge command); `RecallClosureFeature.cs` (new:
quarantine sweep, closure, traceability report);
`Persistence/Configurations/{Inventory/ProductRecallConfiguration,Pharmacy/ShortageAndRecallConfigurations}.cs`;
`API/Controllers/Pharmacy/ShortagesAndRecallsController.cs`; tests. Migration
`20260921195619_AddRecallClosureAndExposure`.

Frontend: `his-pharmacy/src/app/recalls/recall-balance.component.{ts,scss}` (new, its own stylesheet so
the recalls page keeps its budget), `recall.models.ts` (the closure rules mirrored so the screen
explains the refusal instead of waiting for it), `recall.service.ts`, `recalls.page.ts`,
`recalls.spec.ts` (new), `public/i18n/{en,ar}.json`.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`dotnet test --filter "FullyQualifiedName~Recall"` 62/62, the whole `~Pharmacy` suite 470/470, and
`nx run-many -t lint test build -p his-pharmacy --configuration=production` green (93 specs).

## HIS-095 · Pharmacist reconciliation and discharge medication: the differences somebody has to answer for, and a "ready" that is true when it is said · 2026-09-21

- **Pharmacy's pass over the EMR's reconciliation, not a second copy of it.** The clinical record
  classifies each order at a care transition. What it does not hold is where the medication history
  came from, how much it can be trusted, and which medicines nobody could decide about. Those are
  pharmacy's, and without them "reconciliation was done" is a tick box.
- **A review with an open question cannot be signed off.** That is the load-bearing rule: a
  reconciliation marked complete with an unresolved discrepancy reads downstream as "a pharmacist
  checked this", which is exactly the claim §29 exists to make true. The screen disables the button
  and says why.
- **An `Unknown` classification becomes a question, not a silent Continue.** Nobody knowing what a
  medicine was for is the discrepancy reconciliation is looking for, so it arrives as one.
- **A history nobody could obtain is never high confidence.** `NotObtained` forces `Low`, in the
  entity and in the form. A list read off the patient's own bottles and one recited from memory are
  different evidence, and the second is where reconciliation errors live.
- **Stopping, changing, holding or substituting names its reason, from a coded list.** Continuing
  needs no explanation. The new `reason-reconciliation-change` catalogue is what makes "what do we
  change at admission, and why" answerable without reading two hundred free-text notes.
- **A question goes to the prescriber through the existing clarification path (§16), or not at all.**
  A medicine the pharmacy never received has no order for a task to point at, and the command says so
  rather than recording a question that reaches nobody.
- **"Medication ready" is computed, never typed.** The discharge plan's status follows its lines:
  empty is `NotStarted` (pharmacy has not built it — *not* that the patient needs nothing), some
  supplied is `PartiallyReady`, and only all-supplied is `Ready`. `PartiallyReady` is the value most
  systems do not have, and it is the state a patient goes home in without their anticoagulant.
- **Discharge planning reads the claim rather than ringing the pharmacy.**
  `Pharmacy.DischargeMedicationStatus.v1` carries the status and the counts, so a ward board can say
  "3 of 4" instead of only "not ready".
- **What is not built.** The take-home line is typed in rather than picked from the medication
  catalogue (structured picking is HIS-097's substitution work and the product picker it needs); the
  supply does not itself finalize a dispense or print through HIS-081's renderer — it records the
  dispense id and the label time it is given; counselling (HIS-084) is linked by id and nothing on
  the screen raises it; the ward filter on the discharge board is applied client-side over the
  board's own rows; and the intake mirrors the EMR row by row, so a medicine the prescriber never
  reconciled does not appear until somebody adds it.

Backend: `Domain/Entities/Pharmacy/PharmacyReconciliation.cs` (new: review, item, `ReconciliationAction`,
history source and confidence, `ReconciliationRules`); `PharmacyDischargePlan.cs` (new: plan, line,
`DischargeMedicationStatus`, `DischargeStatusRules`); `Events/Pharmacy/PharmacyDomainEvents.cs`
(+`DischargeMedicationStatusChangedDomainEvent`);
`Application/Features/Pharmacy/Reconciliation/PharmacyReconciliationFeature.cs` and
`Discharge/DischargeMedicationFeature.cs` (new: both EMR intakes, worklist, board, per-patient reads,
the decision, history and completion commands, the line commands);
`Features/Pharmacy/Integration/{PharmacyIntegrationEvents,PharmacyIntegrationEnvelopes}.cs`;
`Features/Pharmacy/Reference/PharmacyReferenceFeature.cs`;
`Persistence/Configurations/Pharmacy/PharmacyReconciliationConfigurations.cs` (new);
`Persistence/Seed/{IdentitySeeder,PharmacyReferenceSeeder}.cs`;
`API/Controllers/Pharmacy/PharmacyReconciliationController.cs` (new, two controllers). Migration
`20260921192407_AddPharmacyReconciliationAndDischarge`.

Frontend: `his-pharmacy/src/app/reconciliation/*` and `discharge/*` (new: models with the rules
mirrored so the form asks before the server refuses, services, pages, specs);
`patient-profile/patient-profile.page.ts` (both histories on the chart), `shared/pharmacy-nav.component.ts`,
`shared/pharmacy-reference.service.ts`, `app.routes.ts`, `public/i18n/{en,ar}.json`.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`dotnet test --filter "FullyQualifiedName~Reconciliation|FullyQualifiedName~Discharge"` 75/75, the
whole `~Pharmacy` suite 457/457, and `nx run-many -t lint test build -p his-pharmacy
--configuration=production` green (90 specs, lint clean).

## HIS-094 · Doses after preparation: the ward did not give it, so where did the medicine go · 2026-09-21

- **The other half of a fact the EMR already records.** A ward marks a dose held, refused or missed
  and the eMAR is complete. Pharmacy's record is not: the medicine for that dose left the pharmacy
  and did not go into a patient. Until somebody says where it went, the dispensed quantity and the
  ward drawer disagree — and §27's "BCMA failures should not silently alter Pharmacy dispense
  records" is exactly that disagreement going unnoticed.
- **Pharmacy does not write to the MAR.** The EMR owns it. This consumes `MedicationAdministrationRecorded`
  through the inbox (source `emr`), keyed on the administration id, so a replayed event changes
  nothing and a dose given late is a new message rather than one the guard swallows.
- **A dose nobody dispensed is not pharmacy's problem.** Floor stock, a patient's own supply: there
  is no pharmacy order behind it, so it is marked processed and never reaches the worklist. A
  worklist full of rows nobody can act on is a worklist nobody opens.
- **Delayed is deliberately not "not given".** A late dose is still going to be given. Including it
  would fill the list with rows that resolve themselves — the other way a worklist stops being read.
- **A dose is not chased the minute its time passes.** Wards give medicines in a round, so the
  worklist takes a window (60 minutes by default, set on the screen). What is left after the round
  is a real question.
- **Four honest answers, and Outstanding is not one of them.** Returned (which must name the return
  that moved the stock — HIS-093), wasted on the ward, the dispense reversed (HIS-056), or nothing
  needed. Outstanding is where a dose starts, never something anybody decides; the screen refuses to
  clear a row as returned on its own, because the return is what moves the stock.
- **Three refusals on one order is a pattern, not an accident.** The order's dose summary says so —
  counted per order, because "this patient refuses things" is a conversation and "this order has been
  refused three times" is a prescribing question. The threshold is `Pharmacy:DoseReviewThreshold`.
- **What is not built.** The worklist does not filter by ward from the screen (the query takes one;
  nothing on the page sets it yet), the coded reason is carried through the command and nothing
  offers the catalogue yet, and a dose recorded as returned still has to be linked from the returns
  screen by hand — the return does not yet find the dose it came from.

Backend: `Domain/Entities/Pharmacy/DoseDisposition.cs` (new: entity, `DoseDispositionAction`, and the
`DoseReconciliation` rules); `Application/Features/Pharmacy/Doses/DoseDispositionFeature.cs` (new:
inbox handler, worklist query, disposition command, order summary);
`Persistence/Configurations/Pharmacy/DoseDispositionConfiguration.cs` (new);
`Application/Common/Interfaces/IApplicationDbContext.cs`, `Persistence/ApplicationDbContext.cs`,
`Features/Pharmacy/Verification/PatientParameterPolicy.cs` (`DoseReviewThreshold`),
`Persistence/Seed/IdentitySeeder.cs` (`pharmacy:doses:read`, `pharmacy:doses:reconcile`);
`API/Controllers/Pharmacy/PharmacyDosesController.cs` (new). Migration
`20260921185824_AddDoseDispositions`.

Frontend: `his-pharmacy/src/app/doses/*` (new: models, service, worklist page, the order-detail
reconciliation panel as its own component so the review sheet keeps its budget, spec);
`queue/order-review.page.ts`, `shared/pharmacy-nav.component.ts`, `app.routes.ts`, `public/i18n/{en,ar}.json`.

Verified: `dotnet build GreenLand.slnx -c Release` (0 errors), `has-pending-model-changes` none,
`dotnet test --filter "FullyQualifiedName~DoseDisposition|FullyQualifiedName~DoseReconciliation"`
10/10, the whole `~Pharmacy` suite 440/440, and `nx run-many -t lint test build -p his-pharmacy
--configuration=production` green (78 specs).

## HIS-093 · Return eligibility: seven questions instead of two, a proposal with every reason behind it, and a credit that names the charge it reverses · 2026-09-21

- **Two reasons became seven.** A restock used to be refused for an expired or recalled lot and
  accepted on the word of whoever typed it for everything else. §28 lists five more, and every one is
  a fact the system already holds: whether the product is returnable, whether the packaging is
  confirmed intact, how long a refrigerated medicine was out of storage (HIS-080's hand-over records
  exactly that), whether the preparation was made for one patient, and whether it is controlled.
- **"Nobody recorded it" is not "it was fine".** A refrigerated medicine with no cold-chain record
  counts against a restock exactly as an exceeded limit does. Treating silence as confirmation is
  the failure this check exists to catch.
- **A compounded preparation is never restocked**, whatever else is true of it. A syringe with
  somebody's name on it is not stock.
- **Packaging confirmation is off by default, and that is deliberate.** "Silence is not
  confirmation" is the right rule and the wrong default: this ships into hospitals whose returns
  screen has never asked about packaging, and a policy that refused every restock on the morning it
  deployed would be switched off by lunchtime and take the other six checks with it. A facility turns
  it on when its screen starts asking. (The first cut had it on; five existing tests caught it.)
- **The policy proposes; the pharmacist decides.** `ReturnEligibilityPolicy` is per facility —
  minutes out of storage, the return window, whether packaging must be confirmed — resolved facility
  → enterprise → built-in. What it buys is that the default is right and the exception is visible,
  which is the opposite of a system that silently restocks what it is handed.
- **Every reason, not only the first.** A pharmacist who fixes the packaging wants to see that the
  cold chain is still against them. The reasons are coded rather than a sentence, because "how much
  did we waste last quarter and why" is a question the pharmacy answers to its own management.
- **Expired, recalled and patient-specific go to waste; everything else quarantines.** There is
  nowhere to put the first three back, and the rest still exist and are somebody's decision.
- **Controlled is named and does not block.** The quantity comes back into the register either way
  (HIS-090); the flag is there so the screen can say the destruction chain applies.
- **The credit names the charge it reverses.** `DispenseLineChargeReversedDomainEvent` gained
  `OriginalChargeSourceId` and the return id, and the envelope carries both, so Billing credits by
  identity rather than by matching and does not have to know that the dispense line is the charge's
  key. A return raises it for **every** disposition, not only a restock: the patient did not receive
  the medicine either way, and charging somebody for a vial that came back because it had been out
  of the fridge too long would turn the hospital's storage failure into the patient's bill.
- **Files.** `Domain/Entities/Pharmacy/ReturnEligibility.cs` (policy, inputs, proposal, evaluator),
  `MedicationProduct.cs` (+`IsReturnable`), `PharmacyReturn.cs` (+`RaiseLineCredited`),
  `Events/Pharmacy/PharmacyDomainEvents.cs`;
  `Application/Features/Pharmacy/Dispensing/{ReturnEligibilityFeature,PharmacyReturnFeature}.cs`,
  `Integration/PharmacyIntegrationEnvelopes.cs`;
  `Persistence/Configurations/Pharmacy/ReturnEligibilityConfiguration.cs`, `Seed/IdentitySeeder.cs`;
  `frontend/his-pharmacy/src/app/queue/{order-review.page.ts,queue.models.ts}`, en/ar catalogues.
  Migration `20260921182830_AddReturnEligibilityPolicy`.
- **Permissions.** `pharmacy:returns:govern`.
- **Verified.** Release build clean; no pending model changes; the task filter green at 12 —
  compounded never restocked, the cold-chain limit and the unrecorded case, the packaging rule in
  both directions, the product flag, the return window, controlled named but not blocking, every
  reason reported, and the credit carrying the charge's key; whole `~Pharmacy` filter green;
  `nx run-many -t lint test build -p his-pharmacy` green.
- **Not built, deliberately.** Invoice edits stay §41's, as the task says: this raises the credit
  event and Billing decides what to do with it. There is no screen for the policy — the query, the
  command, the permission and the resolver are there, and the figures are three numbers on a settings
  page nobody has asked for yet. `IsReturnable` defaults to true and no screen sets it, so the
  product flag is an API-level decision until the product form carries it.

## HIS-092 · Documents on pharmacy records: metadata here, bytes in the shared store, versioned by supersession and gated by what kind of document it is · 2026-09-21

- **Metadata in pharmacy tables, bytes in the shared store.** `PharmacyAttachment` holds the file
  name, content type, size, SHA-256, the storage provider and an opaque storage key —
  never a path. The store is `IFileStorageService`, the same one EMR's clinical documents and HR's
  candidate documents already use. *(The task block guessed `IDocumentStore`; the name in this
  codebase is `IFileStorageService` and it is the same idea.)*
- **Versioned by supersession, never by overwrite.** Replacing a compounding worksheet writes a new
  row at the next version and points the old one at it; the old bytes stay. The question asked later
  is "what did the technician actually have in front of them", and an overwritten file cannot answer
  it. A version that has already been replaced cannot be replaced again, and a replacement must
  belong to the same record as the version it replaces.
- **The classification decides who may look, not only the attachment permission.** A destruction
  certificate is a controlled-drug record whatever table it is filed under, so reading one takes
  `pharmacy:controlled:read` on top of `pharmacy:attachments:read`, and attaching one takes
  `pharmacy:controlled:destroy`. Seven classifications map to the permission their subject already
  uses, so there is one answer to "who may see a formulary decision" rather than two.
- **A restricted document is left out of the list, not made into an error.** A panel that refused the
  whole record because one document on it is restricted would hide the six the reader is entitled
  to.
- **Hashed on the way out.** Every download re-hashes the bytes and compares them with what was
  stored, and the answer is recorded with the download. A file that changed under its record is worth
  knowing about at the moment somebody relies on it, not at the next audit — and the bytes are still
  served, because a mismatch is a fact about the store rather than a reason to withhold what may be
  the only copy of a certificate.
- **Every download is recorded**, for the same reason as the controlled-drug access log: a download
  is a read, so the mutation audit never sees it, and "who took a copy of this" is the question asked
  afterwards.
- **Nothing scanned it, and the record says so.** `ScanStatus` defaults to `NotScanned` rather than
  implying clean; an attachment marked `Infected` is refused on download whatever the permissions
  say. A scanner, when the platform has one, sets the status.
- **What may be attached is a short list** — PDF, JPEG, PNG, TIFF, plain text, Word and Excel, at most
  25 MB. Everything else would be somebody using the attachment store as a file share.
- **`gl-attachments` in his-shared**, presentational: the host owns the HTTP, the permissions and the
  classification vocabulary and hands it a list and two outputs, which is what lets Inventory reuse
  it later without pharmacy leaking into the shared library. Wired on the compounding order.
- **Files.** `Domain/Entities/Pharmacy/PharmacyAttachment.cs` (entity, download record and the
  access map); `Application/Features/Pharmacy/Attachments/PharmacyAttachmentFeature.cs`;
  `Persistence/Configurations/Pharmacy/PharmacyAttachmentConfigurations.cs`; `Seed/IdentitySeeder.cs`;
  `API/Controllers/Pharmacy/PharmacyAttachmentsController.cs`;
  `frontend/his-shared/src/lib/ui/attachments/*`, `his-pharmacy/src/app/attachments/attachments.service.ts`,
  `compounding/order-detail.page.ts`, en/ar catalogues.
  Migration `20260921180625_AddPharmacyAttachments`.
- **Permissions.** `pharmacy:attachments:read`, `pharmacy:attachments:write`.
- **Verified.** Release build clean; no pending model changes; `~PharmacyAttachment` green at 10;
  whole `~Pharmacy` filter green; `nx run-many -t lint test -p his-shared his-pharmacy` green at 111
  and 71; production build green.
- **Not built, deliberately.** Malware scanning is the platform's, as the task says: there is no
  scanner to call here, so the status is `NotScanned` and honest rather than assumed. The panel is
  wired on the compounding order only — the other five owners have the entity, the endpoints, the
  permissions and the tests, and each needs a panel on its own page, which is the same shape again
  five times. And the attachment table has no foreign key to its owner, deliberately: the owner is
  one of seven tables, and seven nullable columns with seven constraints would make adding the eighth
  a migration on every attachment row.

## HIS-091 · Service routing: rules that decide which pharmacy an order belongs to, hours a location can actually keep, a STAT lane, and a record of what happened overnight · 2026-09-21

- **Hours a hospital can actually state.** One pair of times for the whole week could not say "the
  satellite closes at 16:00 on weekdays and does not open on Friday", which is what every hospital
  needs to say. `PharmacyLocationHours` is one row per weekday, a weekday with no row is **closed**
  — absence means closed rather than unknown, because routing has to decide and a maybe is not a
  decision — and a shift that runs 22:00 to 06:00 still covers the following morning. A location with
  no weekday rows behaves exactly as it did before this existed.
- **Routing by rule, not by whoever picks the order up.** `RoutingRule` is ordered and the first
  match wins: encounter type, priority, medication class and ward, any of them optional. Rules that
  all apply and are then combined by a score are rules nobody can predict, and "why did this go to
  the main pharmacy" is the question the whole feature exists to answer — so the order stores the
  rule id and the sentence, and the answer is a rule number and a name.
- **A rule whose target cannot hold the medicine is skipped, not obeyed.** A cytotoxic sent to a
  location that cannot prepare one is a mistake in the rules; moving to the next rule is how it gets
  caught rather than acted on. The classes routed on are the ones a location is already gated on, so
  the rule and the flag cannot disagree.
- **Closed means the fallback, or the next rule — never a locked door.** A matched rule whose target
  is shut hands the order to that location's after-hours fallback, and the stored reason says so. If
  there is no fallback the engine tries the next rule rather than queueing the order somewhere nobody
  will see it until morning.
- **Try it before it goes live.** "Test an order" runs the rules against a hypothetical order and
  changes nothing. A person who can see that rule 20 would have sent this to the theatre satellite
  will write rule 20; one who has to find out by dispensing will keep assigning by hand.
- **A STAT lane, not a sixth column.** Every open STAT order, whatever stage it is also in, gathered
  so nobody has to scan five columns for the one that cannot wait. Its SLA is the stage each card is
  really in — HIS-062's thresholds, unchanged — because a lane with an SLA of its own would be a
  second answer to the same question. Delivered and discontinued STAT orders stay out: a lane that
  kept them would grow all shift and stop being read.
- **And a record of the night.** `AfterHoursEvent` stamps a verification, a dispense or a
  controlled-register write made while the location was closed, with the hours as they stood at that
  moment so the record explains itself later. Its own table rather than a flag on three entities,
  because "what happened in this building last night, and who was here" is a question about a night.
  Recording is never a refusal — a night pharmacist who must verify a STAT order at 3 a.m. has to be
  able to, and a block would only move the work onto paper. A location may demand a coded reason, and
  then the reason is asked for before the signature rather than after.
- **Files.** `Domain/Entities/Pharmacy/{PharmacyRouting,PharmacyLocation,PharmacyOrder}.cs`;
  `Application/Features/Pharmacy/Routing/{PharmacyRoutingService,RoutingRuleFeature,AfterHoursFeature}.cs`;
  `Orders/{PharmacyOrderIntake,PharmacyQueueBoardFeature}.cs`; `Verification/VerificationFeature.cs`;
  `ControlledDrugs/ControlledDrugRegistrar.cs`; `Reference/PharmacyReferenceFeature.cs`;
  `Persistence/Configurations/Pharmacy/{RoutingConfigurations,PharmacyCatalogConfigurations}.cs`;
  `Seed/{IdentitySeeder,PharmacyReferenceSeeder}.cs`;
  `API/Controllers/Pharmacy/PharmacyRoutingController.cs`;
  `frontend/his-pharmacy/src/app/routing/*`, `queue/queue.models.ts`, en/ar catalogues.
  Migration `20260921173037_AddServiceRoutingAndAfterHours`.
- **Permissions.** `pharmacy:routing:read`, `pharmacy:routing:govern`, `pharmacy:after-hours:read`.
- **Verified.** Release build clean; no pending model changes; the task filter green at 20; whole
  `~Pharmacy` filter green; `nx run-many -t lint test build -p his-pharmacy` green.
- **Not built, deliberately.** Staff rostering stays HR's, as the task says, so the "on-duty list"
  a STAT notification would go to does not exist here — the lane and the SLA are on the board and no
  notification is sent. Supported service types stay the location's single `ServiceType` plus the
  medication-class flags it already had; a second list of classes would be a second place for the
  same fact to be wrong. The location form does not yet edit the weekly hours or the fallback: the
  domain, the resolver, the migration and the tests are there, and the screen for them is a form over
  an existing shape. And the routing rules editor lists, tests and deactivates rules — creating one
  is an API call today.

## HIS-090 · Controlled-drug custody completion: an authorization matrix the register enforces, a destruction chain with two witnesses, and an audit that records reads · 2026-09-21

- **A matrix, not a permission.** `pharmacy:controlled:*` answers "may this person use the
  controlled-drug screens". It cannot answer "is this person authorized for schedule II at the
  theatre satellite this month", which is what a regulator asks and where a diversion investigation
  starts. `ControlledAuthorization` is role × location × schedule × dates; answering the same
  question with permissions would mean a permission per location per schedule.
- **Enforced at the one place every register write passes through.** `ControlledDrugRegistrar` now
  returns a `Result`, checks the matrix before it posts anything, and every caller — dispense,
  dispense reversal, return, floor-stock issue, kit consumption — stops on a refusal. A gate on the
  screens is a gate with an endpoint around it, and a partial post followed by a failure would be
  worse than either.
- **An empty matrix authorizes everyone, and says so on the screen.** This ships into hospitals that
  are already running; a feature that locks the controlled cupboard on the morning it deploys is a
  feature that gets reverted at two a.m. It binds from the moment somebody grants the first row.
- **The destruction chain is three states because the gap between them is real.** Collected → held in
  the destruction store → destroyed. Stock collected for destruction has left the working shelf and
  has not been destroyed; without that state it is either still counted where it no longer is, or
  written off while it is still in the building. Collection is what moves the stock in Inventory —
  into quarantine, which is precisely "exists, nobody may use it" — and the register records a
  transfer out, not a destruction that has not happened.
- **Two witnesses, not one signature twice.** The collection witness saw it leave the shelf; the
  destruction witness watched it happen. One person who collected a drug and later says it was
  destroyed is the exact gap the chain exists to close, so the destruction refuses a witness who is
  the collector. The method is coded (a regulator counts methods) and the certificate reference is
  recorded.
- **Corrections still never edit.** The register had no mutator for a posted quantity before this
  task and still has none; a correction is a `ReversalAdjustment` that names the entry it reverses,
  and one that does not name it is refused. That is now covered by a test rather than only by a
  comment.
- **The audit records reads.** An export is not a mutation, so the ordinary action audit never sees
  it — and an export is the event an investigation wants: who pulled the whole register for last
  March, how many rows, in what format. `ControlledAccessRecord` records exports and patient-history
  views, written by the handler that serves them rather than by the client reporting itself, and
  exporting takes its own permission because it is a disclosure decision, not a read.
- **The custody chain names both parties.** `CounterpartyUserId` on a register entry, and
  `ReturnedByUserId` on a pharmacy return: a chain with one name per link records who moved the
  stock and not who they moved it to or from.
- **Screens.** A custody page with the matrix, the destruction chain and the access log; an Export
  button on the register page where the location, product and period are already chosen.
- **Files.** `Domain/Entities/Pharmacy/{ControlledCustody,ControlledDrugRegisterEntry,PharmacyReturn}.cs`;
  `Application/Features/Pharmacy/ControlledDrugs/{ControlledAuthorizationFeature,ControlledDestructionFeature,ControlledAccessAuditFeature,ControlledDrugRegistrar}.cs`;
  the five registrar callers; `Persistence/Configurations/Pharmacy/{ControlledCustodyConfigurations,ControlledDrugConfigurations}.cs`;
  `Seed/{IdentitySeeder,PharmacyReferenceSeeder}.cs`; `API/Controllers/Pharmacy/ControlledCustodyController.cs`;
  `frontend/his-pharmacy/src/app/controlled/*`, en/ar catalogues.
  Migration `20260921170210_AddControlledCustodyChain`.
- **Permissions.** `pharmacy:controlled:authorize`, `pharmacy:controlled:destroy`,
  `pharmacy:controlled:export`.
- **Verified.** Release build clean; no pending model changes; `~Controlled` green at 36; whole
  `~Pharmacy` filter green at 395; `nx run-many -t lint test build -p his-pharmacy` green.
- **Not built, deliberately.** The destruction does not post the Inventory write-off itself: the
  collection posts the quarantine leg that takes the quantity out of dispensable stock, and the
  physical write-off stays Inventory's own disposal command — adding a disposal method to
  `IInventoryStockGateway` is an Inventory change this task did not make, and pharmacy writing off
  ledger quantity by itself is what that boundary exists to prevent. The certificate is a reference
  string until HIS-092's attachment store exists. The custody screens read: granting an
  authorization, collecting, holding and destroying all have endpoints, permissions and tests, but no
  form yet, so today they are API-level actions. A ward return with no originating dispense still has
  no path — the return flow requires one, and the returning nurse is now recorded on the returns that
  do.

## HIS-089 · Antimicrobial stewardship: a rounds worklist that names one question per patient, courses that survive an amended order, and a gate that is a stewardship decision rather than a formulary one · 2026-09-21

- **A course, not an order.** `AntimicrobialCourse` holds the clinical context §23 asks for —
  indication from a coded list, the culture being treated against as an EMR laboratory result, the
  planned duration, the start, the review and the stop with a coded reason. It is a separate record
  from the pharmacy order on purpose: an order is a request to supply a medicine and a course is a
  treatment decision, and an amended order (HIS-082) starts a new version of the request without
  restarting the therapy. Counting order rows would restart the days of therapy every time a dose
  changed.
- **The rounds list says one thing per line.** The worklist flags, in order: an agent nobody approved,
  a course past its plan, a culture back that nobody has narrowed against, a drip that could be a
  tablet, a review due, a missing indication. One flag, not six. A list that flags everything is a
  list that gets skimmed, and then the line that mattered is skimmed with the rest — the row still
  carries every column for whoever wants them.
- **Intravenous-to-oral needs the system to know the two are one treatment.** `MedicationConcept`
  gained `OralEquivalentConceptId`; without it nothing knows that intravenous levofloxacin and oral
  levofloxacin are the same agent, and the switch stays something a pharmacist has to remember. A
  candidate is an intravenous order, with an oral form in the catalogue, not already switched, at
  least two days in — day one of a drip is the treatment, not an opportunity.
- **A stewardship gate beside the formulary one.** §6's gate asks whether the formulary restricts a
  medicine. `AntimicrobialPolicy` asks a different question with a different answer: at or above
  which *antimicrobial level* does this hospital want somebody's approval before a pharmacist signs.
  A formulary-approved carbapenem is still a carbapenem. Per facility, resolved facility → enterprise
  → built-in, and the built-in gates only approval-required agents, so nothing changes for a hospital
  that configures nothing.
- **The numbers a programme reports.** Days of therapy per 1000 patient-days (one day per calendar
  day on the agent, whatever the dose count — which is what makes DOT comparable between hospitals),
  restricted share, **median** authorization turnaround (one request that waited over a weekend
  should not describe the week) and stewardship-intervention acceptance over the *answered*
  interventions, because an unanswered one is not a rejected one. The arithmetic is a set of pure
  functions tested against its definitions: these figures are audited, and "the dashboard said so"
  is not a defence.
- **A prescriber's own plan beats the ceiling.** Fourteen days is the default duration exception; a
  six-week endocarditis course with a planned duration of forty-two days is not an exception on day
  twenty. It is the plan.
- **Indications are coded, never typed.** Two new bilingual catalogues ship seeded —
  `antimicrobial-indication` (the usual syndromic list) and `reason-antimicrobial-stop` — because
  §23 counts indications and free text cannot be counted.
- **Screens.** A stewardship page with three tabs: the rounds worklist, the utilization dashboard and
  the policy; plus an antimicrobial-course card on the order review, shown only for an antimicrobial.
- **Files.** `Domain/Entities/Pharmacy/AntimicrobialStewardship.cs` (course, policy and the
  arithmetic), `Domain/Entities/Pharmacy/MedicationConcept.cs`;
  `Application/Features/Pharmacy/Stewardship/{AntimicrobialPolicyFeature,StewardshipWorklistFeature}.cs`;
  `Verification/VerificationFeature.cs`; `Reference/PharmacyReferenceFeature.cs`;
  `Persistence/Configurations/Pharmacy/StewardshipConfigurations.cs`, `Seed/PharmacyReferenceSeeder.cs`,
  `Seed/IdentitySeeder.cs`; `API/Controllers/Pharmacy/PharmacyStewardshipController.cs`;
  `frontend/his-pharmacy/src/app/stewardship/*`, `queue/order-review.page.ts`, en/ar catalogues.
  Migration `20260921161929_AddAntimicrobialStewardship`.
- **Permissions.** `pharmacy:stewardship:read`, `pharmacy:stewardship:record`,
  `pharmacy:stewardship:govern`.
- **Verified.** Release build clean; no pending model changes; `~Antimicrobial|~Stewardship` green at
  16; whole `~Pharmacy` filter green; `nx run-many -t lint test build -p his-pharmacy` green at 63
  specs.
- **Not built, deliberately.** Guideline content stays configurable rather than coded, as the task
  says. Infection Control keeps its read-only baseline role: the existing role model holds that the
  team that watches is not the team that records, and a guard test asserts it, so stewardship courses
  and interventions are recorded by the pharmacist who is accountable for them. `RequireIndication`
  is stored and shown but does not yet refuse a verification — making the indication a hard gate is a
  policy switch this task did not turn on. Patient-days come from admissions, so a purely outpatient
  antimicrobial contributes days of therapy to a denominator it is not part of; an outpatient
  denominator is its own decision.

## HIS-088 · Dose safety: renal function by the facility's chosen equation, paediatric and infusion checks, and a freshness policy that refuses rather than warns · 2026-09-21

- **The arithmetic is kept, not just shown.** `DoseCalculation` stores what was computed *and* what
  it was computed from: age, sex, weight, height, serum creatinine normalised to mg/dL, body surface
  area, the equation and its version, and the moment. A creatinine clearance is worth nothing without
  those — a year later, asked why a dose was reduced, "the system calculated 38 mL/min" is not an
  answer unless the inputs are beside it. Every verification now writes one, whatever its outcome: a
  rejection explained by a dose four times the paediatric limit is exactly the record worth having.
- **The equation is a local decision, and the record says which one ran.** Cockcroft-Gault (1976) is
  what most drug-dosing references are written against; the 2021 race-free CKD-EPI equation is what
  most laboratories now report; a laboratory's own reported clearance beats both where it exists. For
  the same 60-year-old man at 1.0 mg/dL the first says 77.8 mL/min and the second 86.2 — far enough
  apart to change a dosing band — so the number is never displayed or stored without its method.
- **A freshness policy per facility, per risk class.** `PatientParameterFreshnessPolicy` sets how old
  a weight, a creatinine and a liver result may be for each of Standard, HepaticAdjusted,
  RenalAdjusted, Paediatric and HighAlert; an order that is several at once is governed by the
  strictest. The resolver takes the facility's row, then the enterprise row, then the figure from
  configuration — so a facility that configures nothing behaves exactly as it did before.
- **And for the two classes that matter, a refusal rather than a warning.** Until now a missing or
  stale parameter was a block with a documented override behind it, for every order alike. That stays
  right for an ordinary adult order — a block people learn to route around records nothing — and is
  wrong for chemotherapy dosed by body surface area or a child dosed by weight, where the missing
  number *is* the dose. High-alert and paediatric orders now refuse: the permission and the reason
  are both present and neither helps.
- **Paediatric limits from the EMR's own dose rules.** `MedicationDoseRule` gained a daily
  per-kilogram limit and a per-square-metre limit beside the existing per-kilogram and absolute
  ceilings, and pharmacy reads them rather than keeping a second copy that could disagree. Where two
  applicable rules differ the lower ceiling stands. A dose can be reasonable on its own and wrong
  four times a day, so the day's total is checked separately — and a limit that could not be checked
  reports *CannotEvaluate*, never a quiet pass.
- **Infusions.** Total volume and duration give the pump rate in mL/hour, and the dose over the volume
  gives the concentration in mg/mL. None of the three can be read off a prescription — frequency is
  free text, and an infusion's volume and duration are decisions made at the counter — so the
  pharmacist supplies them on the card and the server records what it was given.
- **On the order review**, a dose-safety card shows the renal estimate with its equation, the dose
  against the rules with the limit that applied, the infusion rate, and the inputs the whole thing
  rests on; from there a pharmacist raises an intervention with those numbers already written into
  the recommendation. A new **Parameter freshness** settings page governs the policy.
- **Files.** `Domain/Entities/Pharmacy/{DoseCalculation,PatientParameterFreshnessPolicy}.cs`;
  `Domain/Entities/Emr/DecisionSupportRules.cs`;
  `Application/Features/Pharmacy/DoseSafety/{DoseCalculationFeature,ParameterPolicyResolver}.cs`;
  `Application/Features/Pharmacy/Verification/{PatientParameterPolicy,VerificationFeature}.cs`;
  `Persistence/Configurations/Pharmacy/DoseSafetyConfigurations.cs`; `Persistence/Seed/IdentitySeeder.cs`;
  `API/Controllers/Pharmacy/PharmacyDoseSafetyController.cs`;
  `frontend/his-pharmacy/src/app/dose-safety/*`, `queue/order-review.page.ts`, `queue/queue.models.ts`,
  en/ar catalogues. Migration `20260921154733_AddDoseSafetyCalculations`.
- **Permissions.** `pharmacy:dose-calculations:read`, `pharmacy:dose-calculations:record`,
  `pharmacy:parameter-policy:govern`.
- **Verified.** Release build clean; no pending model changes; `~DoseCalculation|~PatientParameter`
  green at 23 including Cockcroft-Gault and CKD-EPI against their published equations, the mg/kg and
  per-day breaches, the BSA breach, the infusion arithmetic and the high-alert refusal; whole
  `~Pharmacy` filter green at 372; `nx run-many -t lint test build -p his-pharmacy` green at 59 specs.
- **Not built, deliberately.** Pregnancy prohibition logic stays a flag, as the task says. The
  paediatric limits are checked for adults too, because a rule that applies is a rule that applies;
  the field keeps the spec's name. Frequency is still free text on the prescription, so the day's
  total can only be checked when a pharmacist supplies the number of doses — a structured frequency
  on the order would close that, and is not this task.

## HIS-087 · Governed decision support: a versioned presentation catalogue, rules recorded on every signature, and a degraded check that is never silently clean · 2026-09-21

- **Pharmacy governs presentation, not clinical content.** `CdsRule` sets, per facility and per kind
  — allergy, interaction, duplicate therapy, dose range, renal, age, pregnancy, route, monitoring,
  formulary, controlled, look-alike — how severe a finding of that kind is treated as and whether it
  **interrupts** the pharmacist. Which interaction matters at what dose stays the EMR's knowledge
  base, and the screen says so. Interruptiveness is rationed on purpose: a screen that interrupts for
  everything is a screen nobody reads, and then the interruption that mattered is clicked through
  with the rest.
- **Versioned, never edited.** Changing a rule closes the one in force the day before and starts its
  successor at the next version, exactly as a formulary entry does — so a verification signed last
  month is still explicable against the rule as it stood last month.
- **Every signature remembers what judged it.** `VerificationRuleEvaluation` records, per finding,
  the clinical rule's own version as the source reported it, the catalogue version that decided how
  loudly it was shown, the severity, whether it interrupted and whether it was overridden. The
  verification itself now carries the **knowledge source's version**.
- **A source that does not answer degrades the record.** `IDecisionSupportGateway` returns a
  *status* — available, unavailable, timed out — because a call that failed and a call that found
  nothing are the same empty list and utterly different facts, and a screen that cannot tell them
  apart shows a clean bill of health for an order nobody checked. The server decides "degraded" from
  what the source did, not from the client's assertion, and the order review shows a red, bordered
  banner saying the checks did not run and what that means.
- **The governed severity decides whether an override needs a reason.** A hospital that treats
  interactions as contraindications means it for a pharmacist's own finding too, so the finding is
  stored at the governed severity and overriding it takes a coded reason. It is raised, never
  lowered: a quiet catalogue setting cannot silence what a pharmacist marked as serious.
- **Pharmacy can ask about an allergy without editing it** (§19). `RequestAllergyClarificationCommand`
  raises a clarification of type Allergy on the order, linked to the allergy row, with the question
  composed from the allergen, the reaction and the medicine — so the prescriber can answer without
  opening three screens. The allergy record is untouched: a pharmacist who silently "corrects" one
  has removed a clinician's documented observation without their knowledge.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/CdsRule.cs`,
  `.../PharmacyVerification.cs`, `.../PrescriberClarification.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/Cds/{CdsGovernanceFeature,DecisionSupportGateway,AllergyClarificationFeature}.cs`;
  `.../Features/Pharmacy/Verification/VerificationFeature.cs`; `.../DependencyInjection.cs`;
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Pharmacy/{CdsConfigurations,PharmacyDispensingConfigurations}.cs`,
  `.../Seed/IdentitySeeder.cs`;
  `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/PharmacyCdsController.cs`;
  `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/CdsGovernanceTests.cs`;
  `frontend/his-pharmacy/src/app/cds/*`, the degraded banner and allergy-clarification lines on order
  review, route, nav, en+ar i18n.
- Permissions: `pharmacy:cds:read` (Pharmacist, Technician, Manager) and `:govern` (Manager).
- Migration: `20260921151252_AddGovernedDecisionSupport`.
- Not built, stated rather than implied: the timeout is **real but unreachable today** — the
  knowledge base is in the same database, so the gateway's five-second budget can only fire if that
  query hangs; the seam is where a timeout belongs once pharmacy and the EMR are separated, and the
  degraded path is tested through a stub gateway rather than a real timeout. The rules screen
  **reads and re-versions** the catalogue but has no facility selector, so only the enterprise rules
  can be edited from the UI. Nothing on the review screen **raises** an allergy clarification: the
  command and query exist, are permissioned and are tested, and the screen lists what has been
  asked, but there is no button. The knowledge-source version is derived (the highest rule version
  the source answered with) rather than reported by the source itself.
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet ef migrations
  has-pending-model-changes` reports none; `dotnet test --filter
  "FullyQualifiedName~Cds|FullyQualifiedName~Verification"` 18/18 passed; whole `~Pharmacy` filter
  355/355; `npx nx run-many -t lint test build -p his-pharmacy --configuration=production` green
  (54 specs).

## HIS-086 · High-alert and look-alike governance: a control per class, tall-man only where approved, and an override you can count · 2026-09-21

- **The double check is no longer hard-coded.** Until now one line in the product loader said
  high-alert, controlled or hazardous needs a second pharmacist, full stop. That is now the
  **built-in default** rather than the law: `HighAlertPolicy` sets a control per class per facility —
  independent double check, barcode confirmation, an approved workflow request (HIS-085), or an
  explicit confirmation — so a hospital can ask for a scan on look-alikes and a signature on
  chemotherapy without the code choosing for it. A facility that configures nothing sees exactly the
  behaviour it had yesterday, and a test asserts that.
- **Four classes, governed separately.** A medicine can be high-alert *and* controlled *and* a
  look-alike; each class is evaluated on its own, so a facility never has to pick one answer for
  three different risks.
- **Tall-man spelling reaches a screen only once somebody approved it.** `LasaGroup` holds the
  members, the spelling for each as the committee wrote it — `vinCRIStine`, `vinBLAStine` — who
  signed it and from when. The spelling is **stored, not computed**: which letters are capitalised is
  the decision, and a rule that guesses them gives a different answer for every list it has not seen.
  An unapproved group renders the plain name, because an unapproved spelling is a new way to get it
  wrong. A group needs two medicines to be approved at all: one medicine is not confusable with
  anything.
- **The medication picker now says what you might have meant instead.** Search results print the
  approved tall-man form and, underneath, "Not: vinBLAStine" — one call for the whole page of
  results, because a warning that flickers in per row as the user reads is worse than none.
- **The override is the honest part.** A control that can never be overridden stops the one case it
  was not written for — a crash call at 3 a.m. with one pharmacist in the building — and what
  actually happens then is that somebody works around the system and nothing is recorded. Where the
  policy allows it, proceeding takes a **coded reason** from the new
  `reason-high-alert-override` catalogue and lands in `HighAlertOverride`, reportable by location,
  class and window. Where the policy does not allow it, the refusal stands and says so.
- **The refusal names the way through.** "This look-alike medication requires confirmation of which
  medicine is meant. Record an override reason to proceed without it." A refusal that hides the exit
  is how a pharmacist ends up telephoning somebody.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/{LasaGroup,HighAlertPolicy}.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/HighAlert/{HighAlertGovernanceFeature,LasaLookupFeature,HighAlertEnforcement}.cs`;
  `.../Features/Pharmacy/Dispensing/DispenseFeature.cs`; `.../Features/Pharmacy/Reference/PharmacyReferenceFeature.cs`;
  `.../DependencyInjection.cs`;
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Pharmacy/HighAlertConfigurations.cs`,
  `.../Seed/{IdentitySeeder,PharmacyReferenceSeeder}.cs`;
  `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/PharmacyHighAlertController.cs`;
  `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/LasaAndHighAlertTests.cs`;
  `frontend/his-pharmacy/src/app/high-alert/*`, `.../shared/medication-picker.component.ts`, route, nav, en+ar i18n.
- Permissions: `pharmacy:high-alert:read` (Pharmacist, Technician, Manager) and `:govern` (Manager).
- Migration: `20260921144739_AddHighAlertAndLasaGovernance`.
- Not built, stated rather than implied: the governance screen **reads** look-alike groups and
  approves them but does not compose one — `PUT /pharmacy/high-alert/lasa-groups` exists, is
  permissioned and is tested, but there is no member-picker form, so a group is created through the
  API today. The dispense screen does not yet offer the confirmation tick or the override reason
  picker: the command accepts `LookAlikeConfirmedProductIds`, `BarcodeConfirmedProductIds` and the
  override reason, and all three are enforced and tested, but the counter page has no control for
  them. The barcode control is satisfied by the caller asserting a scan happened; it does not itself
  re-verify the code against the line (HIS-081's `scan-check` does that and is still unwired). The
  concept's older `LasaGroupItemId` catalogue label is untouched and still drives the picker's LASA
  mark and the verification context's sibling list — the new group is the governance layer beside it,
  not a replacement, and reconciling the two is its own task.
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet ef migrations
  has-pending-model-changes` reports none; `dotnet test --filter
  "FullyQualifiedName~Lasa|FullyQualifiedName~HighAlert"` 22/22 passed; whole `~Pharmacy` filter
  348/348; `npx nx run-many -t lint test build -p his-pharmacy --configuration=production` green
  (54 specs).

## HIS-085 · Pharmacy's first use of the shared workflow platform: non-formulary, restricted, formulary-change and emergency-override requests · 2026-09-21

- **One request entity, four questions.** `PharmacyAuthorizationRequest` covers a non-formulary
  medicine for one patient, authorization to use a restricted one, a change to the formulary itself,
  and the review of an override already taken. Each starts its **own workflow definition**, because
  they are four different committees' business: a non-formulary request is decided within the hour by
  a duty pharmacist, a formulary change by a committee that meets monthly, and one definition with a
  branch would force one escalation ladder onto both.
- **Pharmacy points at the platform; it does not reach into it.** The request stores the instance,
  task and correlation ids as plain columns — no foreign keys into the workflow schema, which would
  make the two schemas one — and renders the platform's task deep link from them. The start seam is a
  domain-event handler in `Features/Workflow/Integration/`, exactly where Inventory's and HR's live.
- **Best-effort start, like every other module.** Where no definition is published for the kind, the
  request stays Submitted and a pharmacy manager decides it inside the module. A hospital that has not
  configured the committee workflow still has to be able to give a patient a non-formulary medicine.
- **The context carries routing facts, never the narrative.** Ids, kind, requested status, whether an
  override was already taken — the things an approval rule is set against. The clinical rationale note
  stays in pharmacy: copying a paragraph about one patient's failed first-line into the platform would
  put clinical detail in a second place that then has to be governed again. A test asserts the note is
  not in the context JSON.
- **Two guards on the way back in.** The inbox (`IInboxGuard`, keyed `workflow:{instance}:{task}`)
  makes a re-delivered completion a no-op rather than a second decision. The request's own
  **version** check throws away an outcome for a version that has since been rewritten: a returned
  request that is resubmitted is v2, and an approval of v1 arriving afterwards decided a question
  nobody is asking. It is recorded as ignored rather than applied, and the order stays unauthorized.
- **Approval unlocks verification.** A concept whose standing formulary entry says `RequiresApproval`,
  or is Restricted or NonFormulary, cannot be positively verified without an approved request — a
  clarification, a hold or a rejection is not a signature and is not gated. Silence is not a
  restriction: most of the catalogue has no formulary row, and treating that as a block would stop the
  hospital rather than govern it.
- **The emergency override is taken now and reviewed afterwards** (§6). Its own permission, a
  mandatory reason, and the submit that raises the review is part of the same command — so the review
  is not something anybody has to remember to start. It authorizes the order immediately and stops
  doing so if the review goes against it.
- **An approved formulary change becomes a formulary decision**, superseded onto the entry in the same
  shape the formulary editor produces, with the request id as the decision reference.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/PharmacyAuthorizationRequest.cs`,
  `.../Events/Pharmacy/PharmacyDomainEvents.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/Authorization/PharmacyAuthorizationFeature.cs`;
  `.../Features/Workflow/Integration/PharmacyAuthorization/{PharmacyAuthorizationWorkflowCodes,PharmacyAuthorizationWorkflowHandlers}.cs`;
  `.../Features/Pharmacy/Verification/VerificationFeature.cs`; `.../Features/Pharmacy/Reference/PharmacyReferenceFeature.cs`;
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Pharmacy/PharmacyAuthorizationConfigurations.cs`,
  `.../Seed/{IdentitySeeder,PharmacyReferenceSeeder,WorkflowDefinitionSeeder}.cs`;
  `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/PharmacyAuthorizationsController.cs`;
  `backend/tests/GreenLand.Application.Tests/Features/Workflow/PharmacyAuthorizationWorkflowIntegrationTests.cs`;
  `frontend/his-pharmacy/src/app/authorizations/*`, the panel on order review, routes, nav, en+ar i18n.
- Seeded definitions (sensible defaults; the routing is the platform admin's to re-cut):
  `pharmacy-non-formulary-request`, `pharmacy-restricted-medication-authorization`,
  `pharmacy-formulary-change-request` (two steps — a committee decision one person can make alone is
  not a committee decision) and `pharmacy-emergency-override-review`. Entity type
  `pharmacy/PharmacyAuthorizationRequest` joins the starter catalogue.
- Permissions: `pharmacy:authorizations:read`, `:request` and `:emergency-override`. Reference data:
  `reason-non-formulary-request` (8 coded reasons, bilingual).
- Migration: `20260921140544_AddPharmacyAuthorizationRequests`.
- Not built, stated rather than implied: the request sheet on the order review screen **reads** the
  requests and links to the task but does not raise one — the create and emergency-override endpoints
  exist, are permissioned and are tested, but no form posts to them yet. Nothing in pharmacy decides a
  request in-module when no definition is published; the request simply waits, which is the honest
  behaviour but leaves that hospital without a button. The deep link is built from a route format
  constant rather than asked of the platform, so a platform that moves its task route would need that
  constant changed.
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet ef migrations
  has-pending-model-changes` reports none; `dotnet test --filter
  "FullyQualifiedName~PharmacyAuthorization|FullyQualifiedName~Workflow"` 125/125 passed; whole
  `~Pharmacy` filter 338/338; `npx nx run-many -t lint test build -p his-pharmacy
  --configuration=production` green (54 specs).

## HIS-084 · The outpatient counter: a ticket a waiting room can read, a hand-over that names who took it, and counselling that can record a refusal · 2026-09-21

- **The nine pickup statuses are a reading of the order, not a second state machine.** `PickupStatuses`
  lists the statuses spec §13 names, and every one of them is a `PharmacyOrderStatus` the order
  already has. Only `ReadyForPickup` and `PartiallyDispensed` mean "come to the counter": a board
  that says ready while the bag is still being filled teaches patients to queue at the window instead
  of sitting down.
- **The waiting-area board cannot leak, by construction.** `PickupBoardEntryDto` has four fields —
  ticket number, ready, called, issued — and no name, MRN or medicine anywhere in its shape. The
  query reads only those fields, so there is nothing identifying to project by mistake; a test asserts
  the DTO's property list, so adding a patient name to it fails the build rather than a review. The
  screen itself lives outside the app shell: it goes on a wall and has nothing to click.
- **Ticket numbers are short and daily.** `OPD-042` restarts each day per location, because a number
  a pharmacist has to read across a room is a different thing from a document number. Issuing is
  idempotent on the order: asking twice returns the number the patient is already holding, since a
  patient with two numbers will miss one of them.
- **The hand-over is its own record, because the person taking the medicine is not a system user.**
  `DispenseHandover` names them, records **how they were identified** and **how they are related to
  the patient** — both coded reference data, never typed prose, because "how did this leave the
  building" has to be countable — and holds the reference of whatever signature was captured. A
  representative with nothing checked is refused by the entity itself, not by a form.
- **Counselling can say "the patient declined", and that is the point.** `CounselingRecord` carries
  Done, Refused or Unable, with a **coded reason** required for the last two and **coded topics** for
  the first: the question this record answers years later is "was the inhaler technique actually
  shown", and a paragraph of prose cannot be counted. Where the facility's policy blocks, the
  hand-over is refused until a record exists — and a refusal satisfies it, which is why refusals are
  modelled at all. Without that escape a policy with teeth would strand a patient who simply said no.
- **The block sits at the hand-over, not at the finalize.** The stock has to be off the shelf and in a
  bag before anyone counsels over it; refusing the earlier step would leave the supply neither on the
  shelf nor with the patient.
- **The leaflet is rendered from structured data**, in the patient's recorded language or one asked
  for: dose, schedule, route, a short technique note per dose form, precautions derived from the
  medicine's own controlled/high-alert/hazardous flags, and storage from its cold-chain and light
  rules. Nothing depends on somebody having typed the instructions into a comment. A patient with no
  recorded language gets the English sheet rather than a guess.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/{PickupTicket,CounselingRecord}.cs` and
  `Dispense.MarkHandedOverToPatient`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/Pickup/{PickupQueueFeature,CounselingFeature,HandoverFeature,MedicationInstructionsFeature}.cs`;
  `.../Features/Pharmacy/Reference/PharmacyReferenceFeature.cs`; `.../DependencyInjection.cs`;
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Pharmacy/PickupConfigurations.cs`,
  `.../Seed/{IdentitySeeder,PharmacyReferenceSeeder}.cs`;
  `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/PharmacyPickupController.cs`;
  `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/PickupAndCounselingTests.cs`;
  `frontend/his-pharmacy/src/app/pickup/*`, routes, nav, en+ar i18n.
- Reference data: `counseling-topic` (11 topics), `reason-counseling-not-given` (7),
  `identification-type` (6) and `patient-relationship` (9), all bilingual.
- Permissions: `pharmacy:pickup:read`, `:board`, `:manage`, `:handover` and
  `pharmacy:counseling:read`, `:record`, `:govern`.
- Migration: `20260921134040_AddPickupAndCounseling`.
- Not built, stated rather than implied: the hand-over emits **no integration event** — the dispense
  already emitted its finalize events, and a ward delivery raises `DispenseDeliveredDomainEvent`,
  which means something different (a member of staff received it), so overloading it would have made
  both meanings unreliable. HIS-092's document service does not exist, so the signature is a typed
  reference and nothing captures or stores an actual signature. The leaflet's technique notes cover
  four dose-form families and fall back to nothing rather than to filler. The counselling policy has
  no editor screen: the endpoints exist and are tested, but only an API caller can change it today.
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet ef migrations
  has-pending-model-changes` reports none; `dotnet test --filter
  "FullyQualifiedName~Pickup|FullyQualifiedName~Counseling"` 10/10 passed; whole `~Pharmacy` filter
  331/331; `npx nx run-many -t lint test build -p his-pharmacy --configuration=production` green
  (54 specs).

## HIS-083 · Outpatient prescriptions: supply, repeats, validity — and a refill that is refused before the tablets are counted · 2026-09-21

- **A prescription is a supply plan, and pharmacy now writes it down.** `OutpatientPrescription` sits
  over a pharmacy order with the four numbers an outpatient prescription has and an inpatient order
  does not: how much one collection supplies, how many collections it allows, between which dates,
  and **how many days one fill is meant to last**. Days supply is the load-bearing one — it is what
  makes "too soon" answerable at all, and where a prescriber gives none, no too-soon check is claimed
  rather than guessed.
- **The refusals are named, ordered, and only two of them are a pharmacist's to judge.**
  `OutpatientRefillRules` answers with a `RefillBlockReason`: not yet valid, expired, no fills left,
  too soon, or the same medicine already dispensed to this patient recently. Expired beats too-soon,
  because expired is the one the patient has to take back to the prescriber. Too-soon and duplicate
  can be filled past with the new `pharmacy:outpatient:override-refill` permission and a coded reason
  from `reason-refill-override`; validity and exhaustion cannot be, by anybody, because a
  prescription that has run out has run out.
- **The duplicate check crosses locations on purpose.** The case it exists for is the patient who
  collects at the outpatient window in the morning and the satellite pharmacy in the afternoon, which
  a per-location check cannot see. It compares the pharmacy **concept**, never the name: an unmapped
  prescription is not compared at all, because a name match is the guess the catalogue exists to
  avoid.
- **The refusal reaches the pharmacist before the count does.** The page asks `refill-check` for every
  open prescription as it loads, so "too soon until the 25th" is on screen before anyone reaches for a
  bottle — and the answer says whether it is overridable, so the screen never offers a button the
  server will refuse.
- **The fill is counted in the dispense's own transaction**, not by a listener: how many fills a
  prescription has left is not advisory. A reversed dispense gives the fill back and winds the clock
  to the fill before it, so a counting error does not silently cost the patient next month's
  collection.
- **A paper prescription builds the whole chain or none of it.** `EnterExternalPrescriptionCommand`
  creates the clinical order, the pharmacy order and the prescription together, because a dispense has
  to hang off a real order whatever door it came through. The outside prescriber is recorded by name
  and licence; the pharmacist who typed it is the prescriber of record on the clinical row, since
  attributing the clinical decision to somebody who did not make it would be worse. It is refused
  unless the facility's policy allows it, and that policy is **off by default** — this is a legal
  question, and the safe default is the one that needs a decision to turn on.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/{OutpatientPrescription,OutpatientDispensingPolicy}.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/Outpatient/{OutpatientPrescriptionFeature,OutpatientRefillGate,OutpatientFillReversalListener}.cs`;
  `.../Features/Pharmacy/Dispensing/DispenseFeature.cs`; `.../Features/Pharmacy/Orders/PharmacyOrderIntake.cs`;
  `.../Features/Pharmacy/Reference/PharmacyReferenceFeature.cs`; `.../DependencyInjection.cs`;
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Pharmacy/OutpatientPrescriptionConfigurations.cs`,
  `.../Seed/{IdentitySeeder,PharmacyReferenceSeeder}.cs`;
  `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/OutpatientPrescriptionsController.cs`;
  `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/OutpatientPrescriptionTests.cs`;
  `frontend/his-pharmacy/src/app/outpatient/*`, `.../patient-profile/patient-profile.page.ts`, routes, nav, en+ar i18n.
- Permissions: `pharmacy:outpatient:read` (Pharmacist, Technician, Manager), `:manage`,
  `:enter-external` and `:override-refill` (Pharmacist), `:govern` (Manager).
- Migration: `20260921131357_AddOutpatientPrescriptions`.
- Not built, stated rather than implied: the external-entry form does **not** capture the route (it
  sends Oral and the pharmacist corrects the order), and it reuses the encounter and location of an
  order the pharmacy already holds for that patient — a walk-in with no prior order cannot be entered
  from this screen. HIS-092's source-document attachment does not exist yet, so
  `ExternalDocumentReference` is a typed reference, not a scan. The dispense screen does not yet ask
  for the refill-override reason: the endpoint accepts it, the permission gates it and the fill records
  it, but the counter page has no picker, so an override is currently an API-level action. Nothing
  expires a prescription in the background — the rules refuse a fill past `ValidUntil`, but the stored
  status stays Active until something touches it.
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet ef migrations
  has-pending-model-changes` reports none; `dotnet test --filter
  "FullyQualifiedName~Outpatient|FullyQualifiedName~Refill"` 12/12 passed; whole `~Pharmacy` filter
  322/322; `npx nx run-many -t lint test build -p his-pharmacy --configuration=production` green
  (54 specs).

## HIS-082 · Order amendments as versions, replay-proof intake, and lanes for modified, held and stopped orders · 2026-09-21

- **An amendment is a new version, not an edit.** When the prescriber changes what is ordered,
  `PharmacyOrder.Amend` returns the next version as its own row — `OrderVersion + 1`,
  `SupersedesPharmacyOrderId` pointing at the one it replaced — and freezes the previous row as
  `Superseded`. The old version keeps its text, its verification and, crucially, the dispenses made
  under it. That is the whole point: a year later a pharmacist can still answer "what did this order
  say when those doses went out", which an overwrite destroys. Exactly one row per clinical order is
  `IsCurrentVersion`, and the unique index says so, so intake and the queue still see one live entry.
- **A replayed EMR message changes nothing.** Intake now goes through the existing `IInboxGuard`
  (source `emr`) rather than a second inbox of its own. These order events are raised in-process and
  carry no transport id, so the key is the clinical order plus the state that was saved: `RowVersion`
  rotates on every write to the order, so held → resumed → held gets three keys while three
  deliveries of the same event get one. A content fingerprint rides along for a row written without
  the audit interceptor. The outcome is recorded on the inbox row, so the table says what each
  message did, not merely that it arrived.
- **Discontinued now means discontinued.** Until now a part-dispensed order that the prescriber
  stopped was left in `PartiallyDispensed` to preserve its history — which also left it
  **dispensable**. It now moves to a real `Discontinued` status that keeps every dispensed unit and
  refuses further supply, and `Cancel` does the same. The history was never in the status; it is on
  the dispense records, where it stays.
- **§24's way through, and only that way.** A dose that physically left the shelf before the stop
  reached the pharmacy still has to be recorded — an unrecorded dose is worse than a documented
  exception. `FinalizeDispenseCommand` accepts a `RetrospectiveCorrectionReasonItemId` from the new
  `reason-retrospective-dispense` catalogue; it is refused without the coded reason, refused without
  the new `pharmacy:dispensing:retrospective-correction` permission, refused if the reason is not
  from that catalogue, and refused if it is offered for an order nobody stopped. The reason is stored
  on the dispense, so the exception is countable rather than anecdotal.
- **A hold remembers where it was.** `StatusBeforeHold` is stamped when an order is parked and read
  when it resumes, so a held order returns to the stage it left rather than to the back of the queue —
  its verification is a verification of the same version and still counts.
- **Three lanes the spec asks for by name** (§12): Modified, Held and Discontinued join the five
  pipeline columns. Modified and New share a status and are told apart by the version, so the column
  counts are grouped on both in SQL. The Modified card carries the **diff** — medication, dose, route,
  frequency, dates — because "v2" on its own tells nobody whether to re-check the dose, and it warns
  when the previous version already dispensed something. Held and Discontinued have no SLA: they wait
  on somebody outside the pharmacy, and colouring them red teaches people to ignore red. A card can be
  dragged out of Held, never into Modified or Discontinued — the prescriber decides those.
- **Version history on the order screen**, oldest first, naming what each version changed and what was
  dispensed under it. It reads from any version's id, including a superseded one, because a pharmacist
  arriving from an old dispense holds that one.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/{PharmacyOrder,PharmacyOrderStatus,Dispense}.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/Orders/{PharmacyOrderIntake,PharmacyOrderVersionFeature,PharmacyQueueFeature,PharmacyQueueBoardFeature}.cs`;
  `.../Features/Pharmacy/Dispensing/DispenseFeature.cs`; `.../Features/Pharmacy/Reference/PharmacyReferenceFeature.cs`;
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Pharmacy/PharmacyDispensingConfigurations.cs`,
  `.../Seed/{IdentitySeeder,PharmacyReferenceSeeder}.cs`;
  `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/PharmacyDispensingController.cs`;
  `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/{PharmacyOrderVersionTests,DispensingPipelineTests,CycleFillTests,PharmacyQueueBoardReadTests,PharmacyQueueTests,PharmacyReservationTests}.cs`;
  `backend/tests/GreenLand.Domain.Tests/Entities/Pharmacy/PharmacyOrderTests.cs`;
  `frontend/his-pharmacy/src/app/queue/*`, `.../patient-medications/patient-medications.page.ts`, en+ar i18n.
- Migration: `20260921122736_AddPharmacyOrderVersions`. It backfills `IsCurrentVersion = true` before
  creating the filtered unique index — without that every existing queue entry would fall out of
  intake, the queue and the board at once.
- Not built, stated rather than implied: **the EMR has no amend command** (`MedicationOrder` exposes
  only Hold/Resume/Complete/Discontinue), and editing EMR orders is out of this task's scope, so today
  nothing in the product drives the amendment path end to end — pharmacy is ready for it and the
  version chain is exercised by tests that change the clinical row directly. `AmendmentReason` is
  therefore populated on a discontinuation (from the EMR's own reason) and left null on an amendment,
  because the clinical order carries no amendment-reason field and pharmacy does not invent one.
  Nothing renders the retrospective-correction reason picker: the endpoint, the permission and the
  catalogue exist and are tested, but the dispense screen does not yet offer it.
- Also here, because the board grew from five columns to eight: the queue board's stylesheet was at
  its 8 kB per-component budget, so the three duplicated "late/refused" surfaces were factored into one
  `%danger-surface` placeholder and the priority accent into a single custom property. Same rendering,
  less repetition, and the file is back under budget with room.
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet ef migrations
  has-pending-model-changes` reports none; `dotnet test --filter
  "FullyQualifiedName~PharmacyOrderIntake|FullyQualifiedName~PharmacyOrder|FullyQualifiedName~QueueBoard"`
  19/19 passed (Postgres-backed board reads included); whole `~Pharmacy` filter 312/312;
  `GreenLand.Domain.Tests` 1705/1705; `npx nx run-many -t lint test build -p his-pharmacy
  --configuration=production` green (54 specs).

## HIS-081 · Label templates per class, an audited reprint, and a barcode mismatch that stops by risk · 2026-09-21

- **A label class is a rule, not a name.** `PharmacyLabelTemplate` configures a layout per class —
  inpatient unit dose, outpatient prescription, compounded, IV admixture, hazardous, repackaged,
  controlled — with the blocks it carries, its size and which language leads. The mandatory set per
  class is enforced in the entity: a compounded template without a beyond-use date, or a hazardous one
  without its warning, is refused when it is saved rather than discovered on a ward. Templates resolve
  facility-default → enterprise-default → any active one, the same three steps as every other pharmacy
  policy, and only one template per class and facility can be the default.
- **Every label that comes off a printer is on the record**, with who, when, which template and how
  many copies. A reprint of a controlled or high-alert label needs a coded reason from the new
  `reason-label-reprint` catalogue — because a second label for a controlled dose is a second object
  in the world saying "this is that drug for that patient", and if one goes missing and nobody knew a
  second existed, the count that follows is unanswerable.
- **A barcode mismatch stops by risk, and the page is told which.** `CheckLabelScanQuery` compares a
  scanned code against the line in hand and answers with a `LabelMismatchRisk`: high for controlled,
  hazardous and IV-admixture classes and for anything the medicine itself flags as high-alert — a hard
  stop, no override — and low for everything else, which warns. The asymmetry is the point: blocking
  every scan of a paracetamol label that came off the wrong printer teaches people to click through
  warnings, and then the hard stop means nothing either.
- **The class is derived, never chosen.** `LabelClassRules` reads it from the medicine and the
  dispensing location, so a cytotoxic dose gets a hazardous label whoever presses the button. Letting
  the caller name the class would have made the mandatory field set a suggestion.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/{PharmacyLabelTemplate,LabelPrintRecord}.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/Labels/{PharmacyLabelTemplateFeature,LabelPrintFeature}.cs`;
  `.../Features/Pharmacy/Reference/PharmacyReferenceFeature.cs`; `.../DependencyInjection.cs`;
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Pharmacy/PharmacyLabelConfigurations.cs`,
  `.../Seed/{IdentitySeeder,PharmacyReferenceSeeder}.cs`;
  `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/PharmacyLabelsController.cs`;
  `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/PharmacyLabelTemplateTests.cs`;
  `frontend/his-pharmacy/src/app/label-templates/*`, routes, nav, en+ar i18n.
- Permissions: `pharmacy:label-templates:read` (Pharmacist, Technician, Manager) and
  `pharmacy:label-templates:govern` (Manager). Printing and the scan check stay under the existing
  `pharmacy:dispense:label`.
- Migration: `20260921115932_AddPharmacyLabelTemplates`.
- Not built, stated rather than implied: the renderer still produces HIS-053's label shape — the new
  template's blocks are **not yet applied to what `GetDispenseLabelsQuery` returns**, so configuring a
  template changes what is recorded and validated, not yet what prints. The compounded and
  IV-admixture classes are reachable by configuration and by the print audit, but a plain dispense
  line never resolves to them (those belong to preparations, which carry their own record). The
  handheld pages do not yet call `scan-check`; the endpoint and its risk answer exist and are tested.
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet ef migrations
  has-pending-model-changes` reports none; `dotnet test --filter
  "FullyQualifiedName~Label|FullyQualifiedName~PharmacyScan"` 27/27 passed; whole `~Pharmacy` filter
  301/301; `npx nx run-many -t lint test build -p his-pharmacy --configuration=production` green
  (54 specs).

## HIS-080 · Cold chain reaches dispensing: a warm fridge holds its lots, a pharmacist judges them, and an outpatient hand-off is recorded · 2026-09-21

- **An excursion now stops the stock.** An Inventory temperature excursion raises a `ColdChainReview`
  naming the refrigerated medication lots that were in that fridge, what was on hand, and how many
  dispenses of each already went out — the first question anyone asks is who received stock from a
  warm fridge. Until a pharmacist judges them, lot selection (HIS-073) refuses those lots with the
  new `LotBlockReason.ColdChainExcursion`, and no policy override reaches it: whether a vaccine
  survived is a stability assessment, not a preference.
- **The judgement is the pharmacy's, and it is asymmetric on purpose.** Releasing needs the
  pharmacist's name; withdrawing stock needs the assessment that justifies it, because that is the
  record somebody reads in a year. Quarantining or destroying asks Inventory to hold the quantity
  through the same gateway the rest of pharmacy moves stock with; destruction itself stays Inventory's.
  A second decision on the same review is refused — changing one's mind about stability is a new
  assessment, not an edit.
- **The hand-off is where the chain leaves the hospital.** Dispensing a refrigerated product from an
  outpatient pharmacy records a `ColdChainHandoff`: packaging (insulated bag, validated shipper, the
  patient's own box, or none with a short transit), minutes already out of storage, the product's own
  transit allowance, and that the patient was counselled — which the domain requires, not the UI. A
  hand-off beyond the allowance is flagged rather than refused: the medicine has already gone, and
  pretending otherwise would just stop it being recorded.
- **Storage rules are structured.** `MedicationConcept` gained light protection, controlled ambient
  and a transit allowance in minutes, so a storage rule can reach a label and a pick list instead of
  living in a free-text note.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/{ColdChainReview,ColdChainHandoff,MedicationConcept}.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/ColdChain/{ColdChainFeature,ColdChainHandoffFeature}.cs`;
  `.../Features/Pharmacy/Dispensing/LotSelectionFeature.cs`; `.../DependencyInjection.cs`;
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Pharmacy/ColdChainConfigurations.cs`,
  `.../Seed/IdentitySeeder.cs`; `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/ColdChainController.cs`;
  `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/ColdChainTests.cs`;
  `frontend/his-pharmacy/src/app/cold-chain/*`, routes, nav, en+ar i18n.
- Permissions: `pharmacy:cold-chain:read` (Pharmacist, Technician, Manager) and
  `pharmacy:cold-chain:decide` (Pharmacist, Manager).
- Migration: `20260921112915_AddPharmacyColdChain`.
- Not built, stated rather than implied: the task also asks for the storage instruction to print on
  the label (that is HIS-081's template work) and for the special-storage flags to show on the
  medication form and pick list. The flags are modelled and exposed, but no form or label surface was
  changed here. The hand-off is recorded through its own endpoint; `FinalizeDispenseCommand` does not
  yet refuse an outpatient refrigerated dispense that has none — `ColdChainRules.RequiresHandoffAsync`
  exists and is tested, but nothing calls it from the finalize path.
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet ef migrations
  has-pending-model-changes` reports none; `dotnet test --filter
  "FullyQualifiedName~ColdChain|FullyQualifiedName~SuggestLots"` 41/41 passed; whole `~Pharmacy`
  filter 291/291; `npx nx run-many -t lint test build -p his-pharmacy --configuration=production`
  green (54 specs).

## HIS-079 · Emergency carts and procedure kits: sealed, lot-traceable, opened on the record and counted back in · 2026-09-21

- **A sealed cart is no longer a hole in the ledger.** A `MedicationKitTemplate` agrees the standard
  contents; assembling a `MedicationKit` issues those contents out of the owning pharmacy's stock
  FEFO, lot by lot, through `IInventoryStockGateway`. The ledger then says those units are not
  available to dispense, and the kit's component rows say exactly which lots are sitting on which
  ward — which is what lets a recall reach a trolley at three in the morning. A kit the pharmacy
  cannot complete is refused rather than sealed with a gap.
- **Opening one is a record, not an event nobody sees.** Breaking the seal captures who opened it,
  when, and for which patient or case; the seal number is cleared, so a ward can tell at a glance that
  a cart has been into a resuscitation since it was last checked.
- **The post-case count has to add up.** Reconciliation takes used and returned per lot and refuses
  to accept more than went in. What came back goes back on the shelf through an Inventory return;
  what was used stays issued — it is not coming back — and the controlled lines reach the register as
  `IssueToPatient` against the patient and the procedure reference, which is what links theatre
  consumption to the case. A kit holding controlled or high-alert stock cannot be counted by one
  person: the witness is required and cannot be the counter.
- **Refilling keeps what stayed.** What remains in an opened kit counts towards the template, so only
  the gap is reissued, and the unit seals again as the next cycle with a new seal number.
- **Nothing quietly expires.** Each kit carries the soonest expiry among its components; a nightly
  sweep flags sealed units inside the template's warning window, because a cart nobody opens for a
  year is exactly the one whose adrenaline goes out of date.
- **A defect found and fixed while testing this, worth naming because it was silent:** a child entity
  whose Id is assigned in the entity (every aggregate here) and which is added to an *already-tracked*
  parent is inferred by EF as `Modified`, not `Added` — so the insert becomes an UPDATE against a row
  that was never written, and the save fails with a concurrency error. It broke every kit refill. The
  same latent trap existed in HIS-078's floor-stock list editor and the kit-template editor; all three
  now add the child to its `DbSet` explicitly.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/{MedicationKitTemplate,MedicationKit}.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/Kits/{KitFeature,KitLifecycleFeature}.cs`;
  `.../Features/Pharmacy/ControlledDrugs/ControlledDrugRegistrar.cs` (`RecordKitConsumptionAsync`);
  `.../Features/Pharmacy/FloorStock/FloorStockFeature.cs` (the same EF fix);
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Pharmacy/KitConfigurations.cs`,
  `.../Seed/IdentitySeeder.cs`; `backend/src/Presentation/GreenLand.API/{Controllers/Pharmacy/MedicationKitsController.cs,Program.cs}`;
  `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/MedicationKitTests.cs`;
  `frontend/his-pharmacy/src/app/kits/*`, routes, nav, en+ar i18n.
- Naming: the pharmacy types are `MedicationKit*` because Inventory already owns `KitComponent` for
  its logical kits; two `KitComponent`s in one solution would have been a coin toss at every call site.
- Permissions: `pharmacy:kits:read`, `pharmacy:kits:assemble`, `pharmacy:kits:use` (Pharmacist,
  Technician, Manager) and `pharmacy:kits:govern` (Manager).
- Migration: `20260921105817_AddMedicationKits`.
- Not built, stated rather than implied: the frontend scope names a kit-template editor and a
  handheld-friendly reconcile page with the HIS-067 scan directive. One page ships — the kit board
  with break-seal, reconcile and refill dialogs. Templates are managed through
  `PUT /pharmacy/kits/templates` (tested) but have no editor screen, and the reconcile dialog is not
  scan-driven.
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet test --filter
  "FullyQualifiedName~Kit"` 18/18 passed (kits + floor stock); whole `~Pharmacy` filter green;
  `npx nx run-many -t lint test build -p his-pharmacy --configuration=production` green (54 specs).

## HIS-078 · Ward floor stock: an approved list per ward, top-ups that are real Inventory transfers, and a witness at the ward door · 2026-09-21

- **A ward's floor stock stops being a cupboard nobody can see.** A `FloorStockList` names what a
  ward may hold — product, par level, ceiling, the responsible nurse manager — and, crucially, the
  Inventory location the stock physically sits in. The ward's on-hand is then read from stock
  balances rather than a number the pharmacy keeps for itself, which is what spec §38 means by "ward
  stock issue as a real transfer, never a hidden quantity".
- **Two replenishment rules, both with a ceiling.** A par-level run tops the trolley back up to par; a
  consumption-based run replaces what the ward actually used over its look-back window, read from
  Inventory issues out of the ward's own store. Both stop at the ward's maximum, because the failure
  mode of floor stock is not running out — it is a trolley holding six months of a drug that expires
  in three. A ward at par is sent nothing, and says so rather than creating an empty transfer.
- **Every top-up is a lot-explicit FEFO transfer.** Lines are filled from the serving pharmacy's
  eligible lots in first-expiry order, splitting across lots where one cannot cover the ask, so what
  reaches the trolley is what the pharmacy would have dispensed next and a recall can answer which
  ward holds which lot. The transfer is created and approved through `IInventoryStockGateway`;
  Inventory's own dispatch and receipt commands move the stock, so the ward's balance stays a ledger
  fact. A line the pharmacy cannot fill is skipped rather than promised against an unnamed lot.
- **Controlled contents need two people at the ward door.** The witness rule is taken from the
  catalogue when the list is approved and stored on the line, so a later catalogue edit cannot quietly
  relax a signed-off list. A delivery carrying controlled or high-alert stock cannot be received
  without naming a witness, and the witness cannot be the receiver; on receipt the controlled lines
  are posted to the register as `IssueToWard` with that witness, so the custody chain does not break
  where the pharmacy's responsibility ends.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/{FloorStockList,FloorStockReplenishment}.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/FloorStock/{FloorStockFeature,FloorStockReplenishmentFeature}.cs`;
  `.../Features/Pharmacy/ControlledDrugs/ControlledDrugRegistrar.cs` (`RecordFloorStockIssueAsync`);
  `.../Features/Inventory/Common/InventoryStockGateway.cs` (`CreateStockTransferAsync`);
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Pharmacy/FloorStockConfigurations.cs`,
  `.../Seed/IdentitySeeder.cs`; `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/FloorStockController.cs`;
  `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/FloorStockTests.cs`;
  `frontend/his-pharmacy/src/app/floor-stock/*`, routes, nav, en+ar i18n.
- Permissions: `pharmacy:floor-stock:read` (Pharmacist, Technician, Manager),
  `pharmacy:floor-stock:replenish` (Pharmacist, Technician, Manager) and
  `pharmacy:floor-stock:govern` (Manager) — approving what a ward may hold is a governance decision,
  running the top-up is daily work.
- Migration: `20260921103847_AddFloorStock`.
- Not built, stated rather than implied: the task asks for three screens (list editor, ward page, run
  page). One page ships — the ward view with the run action and the witness-aware receipt dialog. The
  approved list is editable through `PUT /pharmacy/floor-stock/lists` but has no editor screen yet;
  it is a form over an endpoint that already exists and is tested.
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet ef migrations
  has-pending-model-changes` reports none; `dotnet test --filter
  "FullyQualifiedName~FloorStock|FullyQualifiedName~StockTransfer"` 10/10 passed; whole `~Pharmacy`
  filter green; `npx nx run-many -t lint test build -p his-pharmacy --configuration=production`
  green (54 specs).

## HIS-102 · Deploy hardening: probes audited, migrations that say what they did, current action majors, and a one-page summary · 2026-09-21

- **The probe failure that broke another repo's deploy does not exist here, and now says so.** Every
  health check runs as the `until` condition of `wait_for`, where bash deliberately suppresses
  `errexit` — so a transient refusal (curl exit 56, a Postgres still opening its socket) retries
  instead of aborting the step. The audit found no bare `X=$(curl …)` capture in any `script:` block
  in any workflow; the only command substitutions were two `docker inspect` reads in CI's smoke step,
  which now go through a `running()` helper that defaults to `unknown` rather than an empty string —
  because an empty string read as a container state is how a probe silently decides the wrong thing.
- **A deploy log can now answer "did anything migrate?".** The two migration scripts are still applied
  unconditionally — there is no switch that skips them, which is precisely why this repo cannot ship
  an image against a database that has not caught up — but the step prints the
  `__EFMigrationsHistory` row count and the last migration id before and after, and one line saying
  whether anything moved. A script that trips `ON_ERROR_STOP` now fails with a single line naming the
  script and the psql error instead of a wall of output.
- **Actions on current majors.** `actions/checkout` v4→v7, `actions/setup-node` v4→v7,
  `actions/setup-dotnet` v4→v6, `actions/cache` v4→v6, `actions/upload-artifact` v4→v7 — each
  verified against that action's own releases page rather than guessed, since a tag that does not
  exist breaks every workflow at once. `appleboy/*` left as they are.
- **One page instead of 500 log lines.** The deploy job ends by writing a `$GITHUB_STEP_SUMMARY`
  block: commit and ref, the two images with their build time and size, the checks that ran, and the
  job result. The migration counts stay in the step log and are not repeated there — the pinned
  `appleboy/ssh-action@v1.0.3` exposes no stdout output to read them back, and bumping it was out of
  scope.
- Files: `.github/workflows/{ci,deploy,diagnose}.yml`; `README.md`.
- Verified: all three workflows YAML-parse with every job still `self-hosted` and the new step inside
  the `deploy` job; `grep -rn '\$(curl|\$(docker' .github/workflows/` → only the hardened smoke
  helper; the migration-failure path was proved with a stub `docker` that makes `psql` fail — a good
  script exits 0, a broken one exits 1 printing
  `FAILED: deploy/adopt-baseline.sql stopped on a psql error -- ERROR: syntax error at or near "this"`
  (no deploy was run); `dotnet build GreenLand.slnx -c Release` → 0 errors; the HIS-101 runner guard
  still passes 2/2.

## HIS-077 · Pharmaceutical acceptance: a pharmacist signs for a received medication lot before it can be dispensed · 2026-09-21

- **A received lot waits for a pharmacist when policy says so.** When a goods receipt is posted,
  every medication line the facility's `PharmaceuticalAcceptancePolicy` covers raises a pending
  acceptance carrying what arrived: lot, expiry, quantity, the manufacturer the delivery actually
  came from, and the manufacturer the pharmacy approved for that product (HIS-076). The default scope
  is controlled and high-alert products — requiring a signature on every carton of paracetamol makes
  the queue long enough that the signature stops meaning anything — and a facility can widen it to
  cold-chain or to every medication, or turn it off.
- **The gate is at dispensing, not a second hold on the stock.** Inventory already receives into
  `PendingInspection` and its own quality inspection is what releases stock to Available. Putting a
  second hold on the same units would give two modules two release paths over one number, which is
  how balances drift. Instead, while an acceptance is pending or rejected, lot selection (HIS-073)
  refuses that lot with the new `LotBlockReason.PendingPharmaceuticalAcceptance`, and no policy
  override reaches it — the point of the check is that nobody dispenses the lot until it is signed
  for.
- **The checks are facts, not a comment box.** Manufacturer approved, lot and expiry legible,
  cold-chain evidence seen on arrival, certificate of analysis seen — four booleans recorded as
  found, so the record answers "what was actually verified" years later. Accepting while declaring a
  check the policy demanded as unseen is refused, naming the missing one, rather than quietly stored.
  A rejection needs a coded reason from the new `reason-acceptance-rejection` catalogue (cold chain
  broken, manufacturer not approved, packaging damaged, …), never free text.
- **A rejection takes the stock off the shelf.** The decision asks Inventory to quarantine what
  arrived, through `IInventoryStockGateway.QuarantineAsync` — the same paired status-move legs
  Inventory's own quality decisions post, under the item/warehouse advisory lock. Releasing it again
  is Inventory's own command under its own permission: undoing a quality hold is not something the
  module that raised it should do alone. If the stock has already moved and cannot be held, the
  refusal still stands and still blocks dispensing; what could not be done is logged rather than
  failing the pharmacist's decision.
- **Where it shows.** A pharmacy Acceptance page lists the waiting lots with the manufacturer
  mismatch called out, and a dialog that records the four checks; the Inventory goods-receipt detail
  gains a read-only "Pharmaceutical acceptance" tab with a pending count, so a storekeeper can see
  that some of what arrived is not dispensable yet and why. en/ar throughout.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/{PharmaceuticalAcceptance,PharmaceuticalAcceptancePolicy}.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/Acceptance/PharmaceuticalAcceptanceFeature.cs`;
  `.../Features/Pharmacy/Dispensing/LotSelectionFeature.cs`;
  `.../Features/Inventory/Common/InventoryStockGateway.cs`; `.../Features/Pharmacy/Reference/PharmacyReferenceFeature.cs`;
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Pharmacy/PharmaceuticalAcceptanceConfigurations.cs`,
  `.../Seed/{IdentitySeeder,PharmacyReferenceSeeder}.cs`;
  `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/PharmaceuticalAcceptanceController.cs`;
  `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/PharmaceuticalAcceptanceTests.cs`;
  `frontend/his-pharmacy/src/app/acceptance/*`, routes, nav, en+ar i18n;
  `frontend/his-inventory/src/app/goods-receipts/{goods-receipt-detail.page.ts,pharmaceutical-acceptance.service.ts}`, en+ar i18n.
- Permissions: `pharmacy:acceptance:read` (Pharmacist, Technician, Manager),
  `pharmacy:acceptance:record` (Pharmacist, Manager) and `pharmacy:acceptance:govern` (Manager) — a
  technician sees the queue but does not sign for a lot.
- Migration: `20260921100451_AddPharmaceuticalAcceptance`.
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet test --filter
  "FullyQualifiedName~PharmaceuticalAcceptance|FullyQualifiedName~QualityInspection"` 20/20 passed;
  `npx nx run-many -t lint test build -p his-pharmacy his-inventory --configuration=production`
  green (his-pharmacy 54, his-inventory 101).

## HIS-101 · Every workflow job runs on the self-hosted runner, and a test keeps it that way · 2026-09-21

- **No job asks for a runner this account cannot use.** All six jobs across `ci.yml`, `deploy.yml` and
  `diagnose.yml` now say `runs-on: self-hosted`. GitHub-hosted minutes have been refused billing since
  2026-09-12, so a hosted job was not a slower job — it was a job that never ran, failing in seconds
  with a billing annotation and telling nobody anything about the commit.
- **The `BUILD_ON_HOSTED` escape hatch is gone.** `deploy.yml`'s build job no longer resolves its
  runner from `${{ vars.BUILD_ON_HOSTED == 'true' && 'ubuntu-latest' || 'self-hosted' }}`, and the four
  steps that existed only for that path — save the images to a tarball, upload it, download it, scp it
  to the box — are deleted along with the `docker load` branch that consumed it. The box builds the
  images and the box runs them, so there was never anything to ship; the variable read plausibly and
  could not have worked. The README section that documented it is rewritten.
- **A missing database can no longer pass as a green build.** CI's backend job keeps its `postgres:18`
  service container, and now waits for it in a step that fails loudly if it never answers. This
  matters because `[RequiresPostgresFact]` tests *skip* when the server is unreachable: without the
  check, a service container that failed to start would have turned the job green while proving
  nothing.
- **Written for one box instead of a fresh VM.** `diagnose.yml` gained a `concurrency` group (the other
  two had one), so a queue of stale runs cannot block the single runner; the CI images job removes its
  smoke container and its two throwaway images in an `if: always()` step; and the buildx GitHub-cache
  backend (`type=gha`) is dropped in favour of the box's own persistent layer cache.
- **The guard.** `WorkflowRunnerGuardTests` fails the build when any `runs-on:` under
  `.github/workflows` is not exactly `self-hosted`, naming the file and line, with a second test that
  the guard is actually reading workflows rather than passing over an empty set.
- Files: `.github/workflows/{ci,deploy,diagnose}.yml`;
  `backend/tests/GreenLand.Application.Tests/Common/WorkflowRunnerGuardTests.cs`; `README.md`.
- Verified: `grep -rn "runs-on:" .github/workflows/ | grep -v "self-hosted"` → no output; each
  workflow parses (YAML load of all three, jobs resolving to `self-hosted`);
  `dotnet build GreenLand.slnx -c Release` → 0 errors; the guard 2/2 passed, then failed with
  `diagnose.yml:19 runs-on: ubuntu-latest` when that line was deliberately flipped, and passed again
  once reverted.

## HIS-076 · Replenishment recommendations from dispensing velocity, and one click that turns them into an Inventory requisition · 2026-09-21

- **The pharmacy can see what it is running out of, and why.** A new Replenishment page per pharmacy
  location lists every product at or below its reorder point with the figures behind the number:
  available (on hand less what is held for patients), reorder point, par, safety stock, the pharmacy's
  own 30-day dispensing velocity, days of cover, the supplier's lead time, and what it would take to
  restore par plus lead-time demand — rounded up to whole packs, because asking the store for seven
  capsules out of a box of twenty wastes a picker's afternoon. Min/max, safety stock and lead time are
  read from Inventory (`StockParLevel`, the approved supplier relationship): the pharmacy keeps no
  second set of planning parameters to disagree with. Deliberately excluded, as on the purchasing side:
  seasonality, admission and theatre schedules, supplier pack contracts.
- **The pharmaceutical constraints travel with the request.** `DepartmentRequisitionLine` gained
  structured fields — approved manufacturer, dose form, storage condition, cold chain, how far
  substitution may go (`SubstitutionAcceptability`: any equivalent / same substitution group only /
  this exact item only) and how hard the line presses (`SupplyPriority`) — so the picker can filter and
  sort on them instead of reading a free-text note nobody can query. Pharmacy fills them from the
  product and its concept; a live shortage or a controlled/high-alert product raises the priority.
- **One click, one requisition, owned by Inventory.** `CreateRequisitionFromRecommendationsCommand`
  (`POST /pharmacy/replenishment/requisitions`, `pharmacy:replenishment:request`) turns the selected
  rows into a single submitted `DepartmentRequisition` addressed to the store that supplies the
  pharmacy (`PharmacyLocation.SupplyingWarehouseId`; refused rather than guessed when unset), created
  through `IInventoryStockGateway` — the same port the pharmacy dispenses and reserves through, so the
  pharmacist acts under a pharmacy permission and Inventory still owns the document. Each row then
  points back at the requisition it became and cannot be requested twice.
- **Recomputed, without rewriting history.** Recommendations are keyed (location, product, day): a
  second run the same day revises the row rather than stacking a second opinion, a row that no longer
  breaches its reorder point is withdrawn, and a row already requisitioned is left exactly as it was
  asked for. Quantity already coming on an open requisition is deducted, so the same shortfall is not
  ordered twice. A nightly job recalculates every active pharmacy; finalizing a dispense recalculates
  just the products it consumed, and a failure there is logged rather than failing the dispense.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Inventory/{SupplyConstraints,DepartmentRequisition}.cs`;
  `.../Entities/Pharmacy/{PharmacyReplenishmentRecommendation,MedicationProduct,PharmacyLocation}.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/Replenishment/PharmacyReplenishmentFeature.cs`;
  `.../Features/Inventory/Common/InventoryStockGateway.cs`;
  `backend/src/Infrastructure/GreenLand.Persistence/Configurations/{Pharmacy/PharmacyReplenishmentConfigurations.cs,Pharmacy/PharmacyCatalogConfigurations.cs,Inventory/DistributionConfigurations.cs}`;
  `.../Seed/IdentitySeeder.cs`; `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/PharmacyReplenishmentController.cs`,
  `Program.cs`; `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/PharmacyReplenishmentTests.cs`;
  `frontend/his-pharmacy/src/app/replenishment/*`, `app.routes.ts`, `shared/pharmacy-nav.component.ts`,
  `public/i18n/{en,ar}.json`.
- Permissions: `pharmacy:replenishment:read` (Pharmacist, Technician, Manager) and
  `pharmacy:replenishment:request` (Pharmacist, Manager) — the technician reads the worklist but does
  not commit the department to a request.
- Migration: `20260921092955_AddPharmacyReplenishmentRecommendations` (the new table, the requisition
  line's constraint columns, the product's two supply rules, and the pharmacy's supplying store).
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet ef migrations
  has-pending-model-changes` reports none; `dotnet test --filter
  "FullyQualifiedName~ReplenishmentRecommendation|FullyQualifiedName~DepartmentRequisition"` 10/10
  passed; `npx nx run-many -t lint test build -p his-pharmacy his-inventory --configuration=production`
  green (his-pharmacy 54, his-inventory 101).

## HIS-075 · A refused stock issue no longer loses the dispense: pending state, retry under the same keys, and a dispensed-vs-issued report · 2026-09-21

- **Inventory refusing a line stops being a dead end.** Finalizing a dispense used to fail the whole
  command when Inventory would not issue — and because the command failed, `TransactionBehavior`
  rolled back the dispense along with the reason it was refused, leaving the pharmacist with an error
  message and no record. A dispense now issues line by line through one shared `StockIssuer`, stops
  at the first refusal, keeps the transactions of the lines that did issue, and comes to rest in the
  new `DispenseStatus.StockIssuePending` carrying the refusal (`StockCommitError`), the number of
  attempts (`StockIssueAttemptCount`) and when the last one was (`LastStockIssueAttemptAt`). The
  command returns Success so that state survives the transaction; the screen says "pending", not
  "dispensed". `StockIssuePending` supersedes `FailedStockCommit`, which no path reaches any more.
- **"Retry issue" re-sends only what is still unissued.** `RetryStockIssueCommand`
  (`POST /pharmacy/dispenses/{id}/retry-stock-issue`, `pharmacy:dispensing:dispense`) rebuilds the
  reservation hold and the already-issued lines, runs the same `StockIssuer`, and is a no-op on a
  dispense that is not pending. Every issue keeps its per-line idempotency key, so a retry after a
  partial success cannot double-issue: Inventory recognises the keys it has already seen. A retry
  that succeeds finalizes the dispense, registers the controlled-drug entries and raises the charge
  events for the lines issued at that attempt — never twice for a line issued earlier.
- **What is dispensed but not issued is now findable.** `DispenseIssueReconciliationQuery`
  (`GET /pharmacy/dispenses/issue-reconciliation`, `pharmacy:dispensing:read`, date window +
  location) reports every line whose Inventory issue is missing (`MissingIssue`), whose ledger entry
  has gone (`IssueNotFound`), or whose issued quantity differs from the line's stock quantity
  (`QuantityMismatch`). It is a report, not a repair: a pending dispense is retried from the order,
  a mismatch is a person's decision. Listed in the reports hub as
  `pharmacy.dispense-issue-reconciliation`.
- **The pharmacist sees it where the work is.** The order review's dispense history shows a
  "Stock issue pending" tag with the refusal text and the attempt count, plus a "Retry issue" button;
  finalizing a dispense that came back pending toasts the refusal instead of "dispensed"; the queue
  board card carries the same tag and action (`stockIssuePendingDispenseId` on the queue item and the
  board card); and `/reports/dispense-issue-reconciliation` is the report screen. en/ar throughout.
- Files: `backend/src/Core/GreenLand.Domain/Entities/Pharmacy/{Dispense,DispenseStatus}.cs`;
  `backend/src/Core/GreenLand.Application/Features/Pharmacy/Dispensing/DispenseFeature.cs`;
  `.../Features/Pharmacy/Orders/{PharmacyQueueFeature,PharmacyQueueBoardFeature}.cs`;
  `.../Features/Reports/ReportsHub.cs`;
  `backend/src/Presentation/GreenLand.API/Controllers/Pharmacy/PharmacyDispensingController.cs`;
  `backend/tests/GreenLand.Application.Tests/Features/Pharmacy/{RetryStockIssueTests,DispensingPipelineTests}.cs`;
  `frontend/his-pharmacy/src/app/queue/{queue.models.ts,queue.service.ts,order-review.page.ts,queue-board.page.ts}`,
  `frontend/his-pharmacy/src/app/reports/dispense-issue-reconciliation.page.{ts,scss}`,
  `frontend/his-pharmacy/src/app/app.routes.ts`, `frontend/his-pharmacy/public/i18n/{en,ar}.json`.
- Migration: `20260920212411_AddDispenseStockIssueAttempts` (two columns on `pharmacy."Dispenses"`).
- Verified: `dotnet build GreenLand.slnx -c Release` (0 errors); `dotnet ef migrations
  has-pending-model-changes` reports none; `dotnet test --filter FullyQualifiedName~Pharmacy`
  248/248 passed; `npx nx run-many -t lint test build -p his-pharmacy --configuration=production
  --skip-nx-cache` green (54 specs).

## HIS-074 · Patient-specific stock reservation: hold at verification, convert at dispense, release on cancel/expiry, reserved-for-whom on the panel · 2026-09-20

- **A verified order claims its stock.** `PharmacyReservationService` decides *whether* from the
  `PharmacyReservationPolicy` in force (controlled / high-alert / high-cost above a unit-cost
  threshold / everything; per facility with an enterprise default and built-in fallback: controlled +
  high-alert, 24 h) or the location's own default (`PharmacyLocation.ReservesAllVerifiedOrders`),
  *what* (the preferred product's Inventory item, the FEFO-suggested lot, the requested quantity
  in stock units) and *for whom* (the order is the business reference:
  `SourceReferenceType = "PharmacyOrder"`, patient and encounter in the notes, number
  `RSV-PHARM-ORD-<order>`). Inventory owns the hold: `IInventoryStockGateway` gained
  `ReserveAsync` / `ConvertReservationToIssueAsync` / `ReleaseReservationAsync` /
  `GetReservationAsync` — the same Available→Reserved legs the Inventory reservation command posts,
  under the same advisory lock, through the port the pharmacy already dispenses through, so the
  pharmacist acts under a pharmacy permission. Verification never fails for want of stock: a hold
  that cannot be placed is logged and skipped. `PharmacyOrder.StockReservationId` /
  `ReservedStockQuantity` keep the reference.
- **Dispense converts the hold**: a line on the held item draws straight out of the Reserved bucket
  (lot = the hold's lot, no lot-override), idempotent on the line's source key — a retried finalize
  reconciles to the issue already posted; the order releases any remainder when it closes.
  **Cancel/discontinue** (clinical intake) releases; the hourly
  `ReleaseExpiredPharmacyReservationsJob` releases holds past the policy TTL (marked Expired) and
  holds of orders that closed without a dispense.
- **Reserved-for-whom** on the availability panel: `ReservedForOrders` per product (order link,
  remaining quantity, lot, expiry; the patient's name only to a caller with `pharmacy:orders:read`),
  rendered by `gl-availability-panel`'s new `reservations` input with a link to the order. "Stock
  held" tags on the queue board card and the order review's dispense section.
- **Settings → Dispensing policies** (`/settings/dispensing`, nav under Configuration): one page,
  per facility or enterprise default, for the lot-selection policy (HIS-073) and the reservation
  policy, each labelled with where its values come from. Endpoints
  `GET|PUT /pharmacy/dispenses/reservation-policy`; `SavePharmacyLocationCommand.ReservesAllVerifiedOrders`.
- Migration `20260920204102_AddPharmacyReservationPolicy`. Tests: `PharmacyReservationTests` (7): reserve at
  verification under the built-in policy (lot, TTL, number, Available→Reserved); policy says no /
  short stock does not fail verification / location default holds; convert at finalize + duplicate
  convert is a no-op; discontinue releases; the sweep releases past TTL and leaves live holds; the
  panel names the patient only with the orders permission; facility policy overrides built-in.
- Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; has-pending-model-changes none;
  `~Reservation|~VerifyPharmacyOrder` 23/23; whole `~Pharmacy` set 245/245; board/queue/role
  24/24; his-pharmacy 54/54, his-inventory 101/101, his-shared 107/107, lint clean, 645.54 kB /
  664.82 kB.

## HIS-073 · FEFO lot selection with policy: suggestion, shelf-life block by treatment duration, per-medication rule, pharmacist override with a coded reason · 2026-09-20

- **The lot is a policy decision, enforced where the stock moves.** `LotSelectionService` evaluates
  the candidate lots for a product at a location (only available, un-recalled, un-expired stock is a
  candidate — quarantined, damaged and expired lots are not offered at all), orders them by the
  medication's `LotSelectionRule` (FEFO default; FIFO; SpecificLotRequired = nothing suggested),
  names one suggestion, and blocks any lot whose remaining shelf life is under the order's
  treatment duration + the facility's margin. `GET /pharmacy/dispenses/lots/suggest` shows exactly
  that; `FinalizeDispenseCommand` runs the same evaluation and refuses what the screen would not
  offer.
- **Finalize rules**: no lot named → the suggestion is issued *lot-explicitly* (or
  `Dispense.LotRequired` under SpecificLotRequired, `Dispense.NoEligibleLot` when nothing fits);
  a non-candidate lot → `Dispense.LotNotEligible` (the two pipeline tests that used to rely on
  Inventory's `Stock.LotExpired`/`Stock.LotRecallBlocked` now see the pharmacy's earlier
  refusal); a shelf-life-blocked lot → `Dispense.LotShelfLifeTooShort` unless the policy allows
  the short-shelf-life override; a non-suggested eligible lot → `Dispense.LotOverrideNotAllowed`
  unless the policy allows lot overrides; every override needs a coded reason
  (`Dispense.LotOverrideNeedsReason`, `reason-lot-override` catalogue, seeded with seven reasons)
  and is recorded on the `DispenseLine` (`IsLotOverride`, `LotOverrideReasonItemId`, new
  `LotOverrideComment`) under the command's audit.
- **`LotSelectionPolicy`** per facility with an enterprise default row and built-in fallback
  (7-day margin, lot override allowed, short-shelf-life override not): `GET|PUT
  /pharmacy/dispenses/lot-selection-policy` (`pharmacy:locations:write` to change).
  `MedicationConcept.LotSelectionRule` on the medication form (select; existing concepts backfilled
  to FEFO by the migration `20260920200845_AddLotSelectionPolicy`).
- Frontend: the order review's lot table is now the suggestion — rank, suggested tag, blocked tag
  with the days left, manufacturer, quantity in both units, the rule and shelf-life requirement in
  words; choosing a non-suggested or blocked lot opens the override dialog (coded reason + comment)
  and the reason travels with the dispense line; a lot picked on the availability panel goes
  through the same gate. The handheld pick line shows the lot's expiry beside its number.
- Tests: `LotSelectionTests` (8): FEFO ordering and exclusion of recalled/expired stock; the
  shelf-life block; FIFO and specific-lot rules; facility policy over enterprise default; implicit
  lot issued explicitly; short lot refused then recorded with the override; non-suggested lot needs
  policy + reason and a recalled lot is never accepted; specific-lot naming is not an override.
- Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; has-pending-model-changes none;
  `~LotSelection|~SuggestLots|~FinalizeDispense` 8/8; whole `~Pharmacy` set 238/238 after the two
  assertion updates; his-pharmacy lint clean, 54/54, 645.43 kB.

## HIS-072 · Pharmacy stock availability by location, straight from Inventory, and the three stock worklists · 2026-09-20

- **Availability panel** (`GET /pharmacy/locations/{id}/availability?conceptId=|productId=`): for
  each product of a medication at a pharmacy location, the six figures spec §8.1/§9 name —
  available, reserved, quarantined, damaged, expired, in transit — read from Inventory's balance,
  lot and transfer read models (a recall-blocked lot counts as quarantined, a lot past its date as
  expired, a dispatched-not-received transfer inbound as in transit); the eligible lots in FEFO
  order with expiry, manufacturer and a near-expiry mark; and the other pharmacy locations holding
  eligible stock, limited to the caller's facility when the scope behaviour restricts them. A
  30-second read-through cache (`IPharmacyAvailabilityCache`) that every Inventory stock event
  invalidates. `GET /pharmacy/stock/items/{itemId}/availability` gives Item 360 the same per
  location. Nothing here writes a quantity (§9).
- **Worklists as an event-fed projection** (`PharmacyStockWorklistItem`): `PharmacyStockWorklistProjector`
  subscribes to the Inventory integration events (issue, return, transfer, receipt, adjustment,
  quarantine, reservation, expiry, recall, count…) and re-evaluates the item/warehouse each names —
  low stock (available ≤ Inventory reorder point, > 0), near expiry (one line per available lot
  inside `Pharmacy:NearExpiryWorklistDays`, default 90), stock-out with open demand (nothing
  usable while pharmacy orders for the medication wait at the location). Lines open, re-measure and
  resolve — never delete — so the list also says how long a shortage lasted. Re-evaluation recomputes
  state, so a redelivered event is harmless. `GET /pharmacy/stock/worklists/{low-stock|near-expiry|stock-out}`
  and `GET /pharmacy/stock/worklists` (counts).
- New permission `pharmacy:stock:read` (Pharmacist, Technician, Manager); `PharmacyOptions.NearExpiryWorklistDays`;
  migration `20260920192711_AddPharmacyStockWorklistItems`.
- Frontend: `gl-availability-panel` in his-shared (presentational, read-only: six figures, FEFO
  lot table with an optional pick, alternatives, skeletons while loading, compact form); pharmacy
  `his-pharmacy-availability` (fetch + product switch) on the **order review** (picking a lot there
  selects it for the dispense; re-reads after a dispense), a compact line on every **queue board
  card**, and three **worklist pages** (`/worklists/low-stock`, `/near-expiry`, `/stock-out`) with
  location filter, resolved history and an expandable panel per line; **Item 360** in his-inventory
  shows the pharmacy panel per location for drug items when the user holds `pharmacy:stock:read`.
- Tests: `PharmacyAvailabilityTests` (six figures split; quarantined/recalled lot excluded; in-transit
  counted; other locations respect the facility scope; cache serves for 30 s until a stock event)
  and `PharmacyWorklistTests` (low stock opens/resolves on events and ignores a redelivery; stock-out
  needs and counts open demand; near expiry is per lot and resolves when the lot is gone; facility
  and location filters; an unrelated event touches nothing); shared panel spec (4), pharmacy
  availability component spec (3), Item 360 spec extended.
- Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; has-pending-model-changes none;
  `~PharmacyAvailability|~PharmacyWorklist` 9/9; `~PharmacyRoleModel|~Permission` 70/70;
  his-pharmacy 54/54, his-inventory 101/101, his-shared 107/107, lint clean, production builds
  645.43 kB / 664.82 kB.

## HIS-071 · Dispensing unit conversions, preferred product per facility, substitution groups as reference data, one medication picker · 2026-09-20

- A product now declares its whole unit ladder: package unit, dispensing unit and **administration
  unit** with exact factors (`UnitsPerPackage`, `AdministrationUnitsPerDispensingUnit`), on top of
  the Inventory item's stock-keeping unit. `PharmacyUnitConversionService` converts between any two
  of them, reusing the item's own `ItemUnitConversions` where the item defines a pair (saving a
  product adopts that factor rather than carrying a second number); the arithmetic keeps numerator
  and denominator apart so 24 tablets of a 12-pack is exactly 2.
- **A dispense reaches the ledger in stock units**: 20 tablets against a box of 10 issues 2 boxes.
  `DispenseLine` stores the quantity *with its unit id* and the `StockQuantity` that moved;
  `DispenseLineInput.UnitOfMeasureId` lets a quantity be entered in boxes and still be kept in
  dispensing units on the line and the order balance. Returns restock through the same conversion;
  the eligible-lot list shows availability in dispensing units next to the stock figure.
- **Preferred product per facility**: `MedicationProductFacilityPreference` (unique per concept and
  facility) with `GET /pharmacy/products/preferred?medicationConceptId=&facilityId=` — the
  facility's choice, else the enterprise default (`IsPreferred`), else nothing. The product form
  lists the facilities where the product is preferred; saving takes the slot from the incumbent.
- **Substitution groups are reference data** (`MedicationSubstitutionGroup`: code, en/ar name,
  retirable) instead of a code typed on each product; the migration turns every distinct legacy code
  into a group and points the products at it. Picker + inline "new group" on the product form.
- **One medication picker everywhere** (`his-pharmacy-medication-picker` on `gl-autocomplete`,
  20 rows, server-side): products, formulary decisions, alternatives (subject and alternative),
  shortage declarations and compounding formula ingredients — the last of these was a `p-select`
  loading fifty concepts. Rows carry controlled / high-alert / hazardous / LASA / non-formulary
  marks and `data-lasa-group` for HIS-086. The search now matches brand names and the therapeutic
  class too, ranks an exact code and a name that starts with the term first, and pg_trgm GIN indexes
  on `lower(name)` (concepts, synonyms, brands) keep the substring match indexed.
- Endpoints: `GET /pharmacy/products/{id}/units`, `GET /pharmacy/products/{id}/convert`,
  `GET|POST|PUT /pharmacy/products/substitution-groups`, `GET /pharmacy/reference/facilities`;
  `ListMedicationProductsQuery` gained `substitutionGroupId`. No new permission: all under
  `pharmacy:products:*`.
- Migration `20260920184623_AddMedicationProductUnitsAndPreferences` (Migrations folder 159,591
  lines, under the 200 k guard). Fixes a latent bug: filtering the product projection after its
  constructor (`Get`/`Preferred`) never translated on EF; filters now go on the entity first.
- Verified: `dotnet build GreenLand.slnx -c Release` 0 errors; has-pending-model-changes none;
  `~MedicationProduct|~UnitConversion|~SearchMedications` 30/30 and the whole `~Pharmacy` set
  221/221; Domain `FormularyEntryTests` 9/9; his-pharmacy lint/test/production build green.

## HIS-060 · Squash the migration history to one baseline, with a safe adoption path for existing databases · 2026-09-20

- `backend/src/Infrastructure/GreenLand.Persistence/Migrations/` now holds **one** migration,
  `20260920173243_Baseline` (plus its Designer and the snapshot): 116,574 lines where the 188
  legacy migrations were 4,062,926. `GreenLand.Persistence` compiles in 1.09 GB of working set
  instead of the > 3 GB that OOM-killed `csc` on every deploy. A guard test fails the suite if the
  folder grows past 200 k lines again.
- A brand-new database gets its schema from the baseline alone; the application's boot-time
  `Migrate()` is unchanged. `dotnet ef migrations has-pending-model-changes` reports none.
- An existing database is carried over without re-running a single legacy migration:
  `backend/deploy/migrate-legacy-idempotent.sql` (the idempotent script generated over the 188
  before they were deleted; one hand edit adds the semicolon a raw `UPDATE` in
  `AddPharmacyOrderStatusChangedAt` lacked, which psql needs inside a `DO` block) catches up any
  database that is behind, then `backend/deploy/adopt-baseline.sql` swaps the 188 history rows for
  the one baseline row — only when the last legacy id is present, never on a half-migrated
  database, and as a no-op when the table is missing or the baseline is already there.
  `backend/deploy/legacy-migration-ids.txt` is the ordered record of what was retired.
- `.github/workflows/deploy.yml` uploads the two scripts, starts only Postgres, runs them with
  `psql -v ON_ERROR_STOP=1` in that order, and only then starts the API. README "Deploying" and the
  new `docs/backend/Shared/migrations.md` explain the three kinds of database, the order, how to
  add a migration from now on, and why the Designer files must never be re-bloated.
- The stashed deploy work from the first HIS-060 attempt is in: build/deploy job split with the
  optional `BUILD_ON_HOSTED` fallback, `backend/.dockerignore` and `frontend/.dockerignore`, and
  the frugal API Dockerfile — `-p:TieredPGO=false` dropped, `DOTNET_GCConserveMemory=9` added
  because `GreenLand.Application` (the largest project, 1.37 GB unconstrained) only fits a 1 GB
  heap cap with it.
- Tests (`MigrationBaselineTests`, 9): a fresh database from the baseline has the same schema as
  one built by the legacy script (`information_schema`/`pg_catalog` dumps compared as sets;
  column order and the constant backfill DEFAULT an `AddColumn` leaves behind are the documented
  exceptions); adopt-baseline on a database at the last legacy id leaves one history row and
  nothing pending, does nothing on one two migrations behind until the legacy script catches it
  up, and does nothing on an empty one; the id list, the script's inserts and the adopt script's
  constants agree with the assembly. Postgres-backed facts skip without a server.
- Verified: `dotnet build GreenLand.slnx -c Release` clean; has-pending-model-changes none;
  9/9 tests green against PostgreSQL 18; `dotnet publish` with the HIS-060 flags under
  `DOTNET_GCHeapHardLimit=0x40000000` + `DOTNET_GCConserveMemory=9`: peak compiler working set
  1,173 MB (GC heap capped at 1 GB), 265 s; the workflow parses.

## HIS-067 · Handheld pharmacy: pick, ward delivery and controlled-drug count by scan · 2026-09-14

- A pharmacy technician on a ≤ 480 px device now works one-handed from **/handheld**: a hub whose
  one scan field goes wherever the code points — a dispense label opens that dispense's **pick**
  with the line already confirmed, a cycle-fill manifest key opens the **ward delivery** for it,
  a register location code opens the **controlled-drug count** there — plus three thumb-sized
  targets for the same. Every page is the shared `his-pharmacy-scan-frame`: one scan field that
  keeps focus and takes the device's terminator (HIS-050), the last scan echoed green or red with a
  tone and a buzz, and what to reach for next.
- **Pick** (`/handheld/pick/:dispenseId`): each line's HIS-053 label confirms that line; a label
  from another dispense, or one whose lot or expiry does not match, is refused with a beep; a row
  can be tapped when a label will not read. **Ward delivery** (`/handheld/delivery`): the manifest
  key opens the batch, each dispense label scanned on the ward ticks its line (already delivered is
  acknowledged, not refused), the nurse taking the batch is named, and confirming marks the ticked
  dispenses delivered to them. **Count** (`/handheld/count`): the register location opens what the
  register holds there with the balance it expects; one tap picks a product, a number pad takes
  the count, the witness is named, and a reconciliation is recorded for the period since that
  product's last count at the location (or since the start of today), with the variance shown at
  once.
- The sidebar gains the **scanner-mode** toggle (the HIS-038 one, for pharmacy) with the wedge
  terminator row under it; the nav and the palette gain "Handheld"; the labels page offers "Pick by
  scan". `ScanFeedbackService` (the inventory tones) moves to his-shared.
- Backend: `POST api/v1/pharmacy/scan` now returns `{ kind, dispenseLine, manifest,
  registerLocation }` — `ResolvePharmacyScanQuery` routes by the code's shape to
  `ResolveManifestScanQuery` (`pharmacy:dispensing:read`; fills by the cycle-fill note, ward from
  the key, delivery state per line), `ResolveRegisterLocationScanQuery` (`pharmacy:controlled:read`;
  register balances per product and lot, last count), or the existing dispense-label resolution.
  No migration.
- Files: backend `Features/Pharmacy/Dispensing/PharmacyScanFeature.cs` (new),
  `PharmacyDispensingController.cs` (scan endpoint), tests `PharmacyScanTests` (3); his-shared
  `ui/scan-input/scan-feedback.service.ts` (new, exported); his-pharmacy `handheld/{handheld.models,
  handheld.service,scanner-mode.service,scan-frame.component(+scss),scan-line.scss,handheld-hub.page(+scss),
  dispense-pick.page,ward-delivery.page(+scss),controlled-count.page(+scss),handheld.spec}.ts` (new;
  spec 5), routes, `shared/pharmacy-nav.component.{ts,scss}`, `shared/pharmacy-commands.ts`,
  `queue/queue.service.ts` (`dispense(id)`), `queue/dispense-labels.page.ts`, i18n en/ar
  `handheld.*`, `nav.handheld`, `palette.cmd.goHandheld`, `labels.pickByScan`.
- Verified: `npx nx run-many -t lint test build -p his-shared his-pharmacy --configuration=production`;
  `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter "~PharmacyScan|~DispenseLabel"`
  (figures in LOG).

## HIS-050 · Scanner mode takes Tab-terminated wedges and keeps focus across dialogs · 2026-09-14

- A wedge that ends a code with **Tab** (the Zebra DataWedge / Honeywell default) now submits the
  scan instead of moving focus and leaving the code sitting in the field. `glScanInput` has a
  `terminator` input — `enter | tab | both | timeout`, default `both` — and Enter always ends a
  code whatever the setting (a person typing one by hand has nothing else to press). An empty Tab
  still moves focus, so a keyboard user can leave the field. `timeout` is for a wedge with no
  suffix at all: the code is taken `terminatorTimeoutMs` (50 ms) after the last key.
- When a PrimeNG dialog or confirm opens over a scanner page, the scan field no longer fights it
  for focus: `ScanFocusService` watches the document for `[role=dialog]` / `[role=alertdialog]`
  panels, pauses refocus while one is open, and gives the field focus back when it closes. A
  hardware scan fired while the dialog is open is recognised by its speed (four or more keys under
  35 ms apart): it is routed to a scan field inside the dialog if there is one, otherwise struck
  out of whatever input it landed in and answered with a beep — never left in an unrelated field.
- his-inventory: the receiving, picking and counting frame passes the device's terminator; under
  the sidebar's scanner-mode toggle a **"Wedge ends a code with"** row (Enter / Tab / either /
  silence) keeps the choice beside the flag, for the session, on the device. Also carried here:
  the HIS-070 follow-up that replaces his-inventory's own density service with the shared one.
- Files: his-shared `ui/scan-input/scan-focus.service.ts` (new, exported),
  `scan-input.directive.ts` (terminator, timeout, accept(), focus registration),
  `scan-input.directive.spec.ts` (+4: Tab / enter-only, timeout, dialog pause and restore, burst
  strike / route / beep); his-inventory `scanner/scanner-mode.service.ts` (terminator),
  `scanner-mode.spec.ts` (+1), `scan-frame.component.ts`, `shared/inventory-page.component.{ts,scss}`
  (settings row), i18n en/ar `scanner.terminator.*`.
- Verified: `npx nx run-many -t lint test -p his-shared his-inventory && npx nx build
  his-inventory --configuration=production` (figures in LOG).

## HIS-070 · Dark mode, density and per-user screen preferences · 2026-09-14

- The shell's theme control now walks **system → light → dark**: `system` follows
  `prefers-color-scheme` and changes with it, and the resolved theme is written as `data-theme` (the
  attribute the tokens and PrimeNG's `darkModeSelector` key on) and as `color-scheme`, so native
  scrollbars and form controls follow too. Beside it, a **density** control switches comfortable /
  compact (`data-density`): tables, cards, page stacks and controls tighten through tokens; type
  size does not change. Both controls are on in every module app (`showThemeToggle` defaults on).
- **Per user:** `GET/PUT api/v1/users/me/preferences` (`{ theme, density }`) — one row per user
  in `shared.UserUiPreferences`, defaults when none. localStorage still gives the first paint; once
  signed in, the server copy wins and every later change is written back, debounced to one write.
- **Tokens:** dark mode gets its own primary (`#2dd4bf`, hover/active steps, near-black text on it)
  instead of the light teal on near-black at 3.1:1; `--gl-color-text-subtle` (3.08:1 on white) and
  `--gl-color-success-fg` (4.45:1 on its chip) are corrected; density tokens
  `--gl-card-padding` / `--gl-control-padding-y` / `--gl-stack-gap` join the table pair; print
  tokens `--gl-print-ink` / `--gl-print-ink-muted` / `--gl-print-paper` name the only black and
  white a print stylesheet may use. The PrimeNG preset's light and dark surface scales are the token
  palette, and its table, input and button paddings read the density tokens.
- **Guards:** `tokens.spec.ts` measures 36 text/background pairs in both themes at ≥ 4.5:1 from
  tokens.scss itself; `design-tokens.spec.ts` in each app fails on any hex / rgb() / hsl() literal
  outside `index.html`'s `theme-color`. The sweep took his-pharmacy's 14 badge colours and 8
  print-label colours and his-inventory's 4 chart fallbacks (now re-read on theme change) to zero;
  his-inventory's own dark-primary override moved into the shared tokens.
- Follow-up (same task): his-inventory had its own `DensityService` (key `gl-inventory-density`)
  writing the same `data-density` attribute as the shared one — two writers, two keys. The local
  service and its spec are removed; the page-header toggle drives the shared service, which reads
  the old key once so nobody's choice is lost.
- Files: backend `Domain/Entities/Shared/UserUiPreference.cs`, its configuration, DbSets,
  `Features/Shared/UiPreferences/UserUiPreferencesFeature.cs`, `Controllers/Shared/UserPreferencesController.cs`,
  migration `AddUserUiPreferences`, tests `UserUiPreferencesTests` (2); his-shared
  `services/theme/{theme,density,user-preferences}.service.ts` (+specs 7), `tokens.scss`,
  `layout.scss`, `greenland-preset.ts`, `app-shell-layout.component.ts`, `tokens.spec.ts`;
  his-inventory `styles.scss`, `dashboard.page.ts`, `design-tokens.spec.ts`; his-pharmacy
  `pharmacy-page.scss`, `dispense-labels.page.scss`, `design-tokens.spec.ts`; i18n en/ar
  `common.*` in both apps.
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter
  "~UserUiPreferences|~NotificationCentre|~ReportsHub"`; `npx nx run-many -t lint test -p
  his-shared his-inventory his-pharmacy`; production builds of both apps (figures in LOG).

## HIS-068 · Procurement wizard: lines → suppliers → RFQ → quote comparison → award → purchase orders · 2026-09-14

- `/procurement/wizard` is one guided flow for a buyer. **Lines** come from a requisition
  (`?requisitionId=`), an item (`?itemId=&warehouseId=&quantity=` — Item 360's new "Source via
  RFQ" button, the dashboard's "Start procurement" link, the palette) or by hand. **Suppliers** are
  chosen with their six-month scorecard (on-time, fill rate, grade) and what their catalogue lists
  for these items (lead time, last price, MOQ, preferred) beside each name; preferred suppliers
  start ticked. **Send** creates and sends the RFQ — the RFQ id in the URL is the draft, and
  reopening it lands on the step its status implies. **Compare** is a matrix (`gl-compare-table`)
  with one column per quotation carrying lead time and scorecard badges, one row per line, the
  best price starred and pre-picked, last price and change under each cell, and expired, stale,
  unavailable or below-MOQ offers written as warnings; picking a cell awards elsewhere, and
  **Award** sends one call per winning quotation for the lines not yet awarded. **Order** creates
  one purchase order per winning supplier priced from the award, its terms pointing back at the
  quotation and the requisition, submits it, and approves and sends it where the caller may —
  each order's state is reported.
- Backend: `GetQuoteComparisonQuery` (`GET inventory/rfqs/{id}/quote-comparison`) folds the
  spec §6.4 grid, the supplier catalogue and the scorecard into columns and cells with the best
  price and a per-row recommendation on price alone (available, unexpired, current version); the
  scorecard is optional — a caller who may not read it gets null hints, not zeros.
  `GetProcurementSupplierHintsQuery` (`GET inventory/rfqs/supplier-hints?itemIds=`) is the
  supplier step's read. No new tables.
- Files: `Features/Inventory/Procurement/ProcurementWizardFeature.cs` (new), `RfqsController`
  (+2 endpoints), tests `QuoteComparisonTests` (3); his-shared
  `ui/compare-table/compare-table.component.{ts,scss,spec.ts}` (new, exported); his-inventory
  `procurement/{procurement.models,procurement.service,procurement-wizard.page(+scss,spec)}.ts`
  (new), route, `item-360.page.ts` (Source via RFQ), `dashboard.page.{ts,scss}` (Start
  procurement), `inventory-commands.ts` (palette), nav entry, `purchase-order.models.ts`
  (`unitCost` on a create line), i18n en/ar `procurement.*` and the entry-point labels.
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter
  "FullyQualifiedName~Rfq|FullyQualifiedName~Quotation|FullyQualifiedName~PurchaseOrder"` 83/83;
  `npx nx run-many -t lint test build -p his-inventory --configuration=production` lint clean, 102/102,
  664.04 kB; his-shared lint clean, 87/87.

## HIS-069 · Reports hub with saved filters, localised CSV (closes HIS-051) and print · 2026-09-14

- `/reports` in inventory and pharmacy (shared `gl-reports-hub`) lists every report the caller may
  open — 18 inventory reports and the pharmacy analytics, controlled-drug register, interventions,
  shortages and recall traces beside them — grouped by area with a description in the UI language,
  the caller's saved filter sets under each, and **Run**, **CSV · EN / CSV · AR** (where a list
  stands behind the report) and **Print**. A report page shows a toolbar in the shell header
  (`gl-report-toolbar`) with **Save filters** (the page's current query string under a name),
  the same CSV buttons with the page's filters, and Print; the hub's Print opens the report with
  `?print=1` and the shell prints it once it has loaded.
- CSV exports now carry headers and enum cells in the requested language (HIS-051): every list
  the UI exports (19 of them) has a column map reflected from its DTO with every header labelled
  in `ExportLabels` (ar/en), enum values by label, dates `dd/MM/yyyy` for Arabic and ISO for
  English, yes/no localised, RFC 4180 quoting, UTF-8 BOM. `Accept-Language` decides, sent by every
  request from the new `languageInterceptor` (the UI's language) or explicitly by the hub's two
  buttons. Pharmacy lists answer `?format=csv` too. A list without a map still exports as before.
- Backend: `Common/Export/{ExportColumnMap,ExportLabels}.cs` (map, values, writer, registry),
  `Features/Inventory/Exports/InventoryExportMaps.cs` (19 maps + the exported-endpoint list),
  `Features/Reports/ReportsHub.cs` (`ReportCatalog`, `ListReportsQuery` permission-filtered,
  saved filters list/save/delete — per user, a name saved again replaces), `SavedReportFilter`
  entity + migration `AddSavedReportFilters` (`shared.SavedReportFilters`), `ReportsController`
  (`GET api/v1/reports?module=`, `GET/POST/DELETE …/saved-filters`), `CsvExportResultFilter`
  (registry + language). Tests: `ExportColumnMapGuardTests` (4: every exported list mapped with
  every scalar column, every header in Arabic, every exporting report mapped, writer/quoting/
  languages), `ReportsHubTests` (3), `CsvExportResultFilterTests` (+2).
- Frontend: his-shared `ui/reports/{reports.service,reports-hub.component(+scss,spec),report-toolbar.component}.ts`,
  `http/language.interceptor.ts` (registered in `provideGreenLandShared`), shell layout toolbar +
  `?print=1`; his-inventory / his-pharmacy `reports/reports-hub.page.ts` + `/reports` routes + nav
  entries; i18n en/ar `reports.*`, `nav.reportsHub`.
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter
  "FullyQualifiedName~Export|FullyQualifiedName~Report"` 243/243; API `~CsvExport` 7/7; `npx nx run-many -t
  lint test -p his-shared his-inventory his-pharmacy` 85 / 97 / 42, lint clean; production builds
  his-inventory 663.59 kB, his-pharmacy 643.50 kB.

## HIS-065 · Patient medication profile v2: flags, parameters card, pending orders and a timeline · 2026-09-14

- `/patients/:id/profile` in pharmacy is one page per patient. Pinned at the top, before anything
  else: active allergies from the EMR record, active decision-support alerts, and the high-alert,
  controlled and restricted-antimicrobial medications among the open orders — with an explicit
  notice when decision support has no active rules at all. Then the HIS-055 parameters card (the
  review page's own reading, with the renal/hepatic needs of every open order applied), the
  orders still in the pipeline each with "Open in queue", and a timeline of everything pharmacy
  did for the patient — orders, verifications, clarifications, dispenses, deliveries, reversals,
  returns, interventions — newest first, filtered by kind chips and a date window, paged with
  "load more", each entry a link into the order review. Reached from the patient-medications page
  ("Open full profile") and from palette patient hits.
- The timeline is the new shared `gl-timeline` (tokens only, RTL through logical properties, a
  link only where there is somewhere to go); Item 360's movements now use it too.
- Backend: `GetPatientMedicationProfileQuery` (`GET pharmacy/patients/{id}/profile?kinds=&fromDate=
  &toDate=&pageNumber=&pageSize=`; `pharmacy:orders:read`) unions the existing read models —
  each bounded to the latest 200 — and filters, sorts and pages in memory; flags and alerts are
  read, never re-derived (spec §17/§19). No new tables.
- Files: `Features/Pharmacy/PatientProfile/PatientMedicationProfileFeature.cs` (new),
  `Controllers/Pharmacy/PatientMedicationProfileController.cs` (new), `PharmacySearchProviders`
  (patient hit → profile), tests `PatientMedicationProfileTests` (3: union + flags + pending,
  filters + paging, not-found) + GlobalSearchTests route; his-shared
  `ui/timeline/timeline.component.{ts,scss,spec.ts}` (new, exported); his-pharmacy
  `patient-profile/{patient-profile.models,patient-profile.service,patient-profile.page(+scss,spec)}.ts`
  (new), `app.routes.ts`, `patient-medications.page.ts` (profile button), i18n en/ar
  `profile.*`, `patientMeds.openProfile`; his-inventory `item-360.page.{ts,scss}` (movements on
  `gl-timeline`).
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter
  "FullyQualifiedName~PatientMedication|FullyQualifiedName~Pharmacy"` 208/208; `npx nx run-many -t lint test
  -p his-shared his-pharmacy` 80 / 42 (+ his-inventory 97 for the timeline reuse), lint clean; production
  builds his-pharmacy 642.03 kB, his-inventory 661.94 kB.

## HIS-064 · Item 360: one page per item with balances, lots, movements, suppliers, cover, documents and recalls · 2026-09-14

- `/items/:id/360` shows everything about an item on one page: a sticky header with the identity,
  the key figures (on hand, available, quarantined, lots expiring within 90 days, open documents,
  open recalls) and the actions that pre-fill the forms behind them — **Order** (purchase order
  with the item, its warehouse and, from a supplier row, that supplier), **Adjust**, **Transfer**,
  **Print label** (the barcodes page on its labels tab with the item chosen) — plus a link to the
  master-data form; then tabs: Overview (stock by warehouse / location / status, days of cover
  against reorder point, par and lead time per warehouse, recalls), Lots (expiry, days left,
  stock, blocked/expired/expiring-soon), Movements (a timeline of the last 50, in/out), Suppliers
  (catalogue price, last receipt cost, lead time, preferred), Documents (open purchase-order lines
  and announced shipments with outstanding quantities). Item list rows now open the 360 (editing
  is its own button), and palette hits for items and lots land here (`?lot=` opens the lots tab
  with the row marked).
- Backend: `GetItem360Query` (`GET inventory/items/{id}/360`; `inventory:items:read`,
  facility-scoped through the warehouse — recalls stay estate-wide) reads grouped sub-queries:
  balances as one GROUP BY, lots with a correlated SUM and warehouse COUNT, the last receipts per
  supplier from a bounded read, StockCoverReader per warehouse with par levels, open PO lines and
  announced ASN lines as joins. The response carries a weak ETag over the parts that change; the
  controller answers 304 to a matching If-None-Match. No new tables.
- Files: `Features/Inventory/Items/Queries/GetItem360/GetItem360Query.cs` (new; DTOs, handler,
  `Item360Reader`), `ItemsController` (`/360` with ETag), `InventorySearchProviders` (item and lot
  routes → 360), tests `Features/Inventory/Items/Item360Tests` (5, Postgres: shape, figures,
  facility narrowing, ETag stability, not-found) + GlobalSearchTests route; his-inventory
  `items/item-360.page.{ts,scss,spec.ts}` (new), `item.models.ts`, `item.service.ts`
  (`get360`), `routes/items.routes.ts`, `item-list.page.ts` (row → 360, Edit button),
  `adjustment-form` / `warehouse-transfer-form` (`?itemId=&warehouseId=` prefill),
  `barcode.page.ts` (`?tab=&itemId=`), i18n en/ar `item360.*`, `items.list.edit`.
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter
  "FullyQualifiedName~Item360|FullyQualifiedName~Items"` 74/74 (with ~GlobalSearch); `npx nx run-many -t lint test build -p
  his-inventory --configuration=production` lint clean, 97/97, 661.94 kB.

## HIS-066 · Notification centre in the shell: bell, grouped inbox, mark-read, deep links, per-category preferences · 2026-09-14

- Every app shell now has a bell (`gl-notification-bell`) with the unread count, polled every 60 s
  while the tab is visible (the API has no push hub, so polling is the wire). Its panel is the
  caller's inbox grouped by category — inventory alerts, pharmacy alerts, tasks, workflow outcomes
  and steps, SLA reminders, escalations, system — newest first, with per-group and whole-inbox
  "mark read"; opening a row marks it read and follows its deep link, as a router link inside the
  app or a plain navigation into the other module (marked external).
- Settings → Notifications (`/notification-settings` in inventory and pharmacy, hosting the shared
  `gl-notification-preferences`) is a per-category matrix of in-app and e-mail switches saved as
  one write. The in-app switch is what the HIS-041/057 alert handler now honours: a person who
  switched a category off is not written to, everyone else who holds the role still is. Escalation
  is locked on (spec §35) and the server refuses to mute it.
- Backend: `Features/Notifications/NotificationCentre.cs` (new) — `NotificationCategories`
  (the engine's five + `inventory-alert`, `pharmacy-alert`, `system`), `ListMyNotificationsQuery`
  (paged, category/unread filters), `GetMyNotificationBadgeQuery` (grouped unread counts),
  `MarkNotificationReadCommand` (someone else's is not-found), `MarkAllNotificationsReadCommand`
  (optionally one category), `GetMyNotificationPreferencesQuery`, `SetMyNotificationPreferencesCommand`,
  `NotificationPreferencePolicy.FilterRecipientsAsync`; all authenticated-only, since it is one's
  own inbox. `WorkflowNotificationPreference.InAppEnabled` (migration
  `20260914171739_AddNotificationPreferenceInAppEnabled`, default true).
  `Controllers/NotificationsController.cs`: `GET api/v1/notifications`, `GET …/badge`,
  `POST …/{id}/read`, `POST …/read-all?category=`, `GET/PUT …/preferences`.
  `AlertEventToNotificationHandler` filters recipients through the policy.
- Files: the above, tests `Features/Shared/NotificationCentreTests` (4: preferences honoured by the
  alert handler — the acceptance test — defaults + locked escalation, inbox/badge/mark-all by
  category, mark-read ownership); his-shared `ui/notifications/{notification.models,
  notification.service,notification-bell.component(+scss),notification-preferences.component}.ts`
  + bell spec (6), shell layout bell + `notificationSettingsRoute` input, `index.ts`;
  his-inventory / his-pharmacy `notification-settings/notification-settings.page.ts` + routes; i18n
  en/ar `notifications.*` in both apps.
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter
  "FullyQualifiedName~Notification|FullyQualifiedName~Alert"` 69/69; `npx nx run-many -t lint test -p
  his-shared his-inventory his-pharmacy` 78 / 92 / 38, lint clean; production builds his-inventory
  661.94 kB, his-pharmacy 642.16 kB.

## HIS-063 · Global search and a command palette in the shell · 2026-09-14

- `Ctrl/⌘+K` anywhere in the inventory or pharmacy shell (or the search button in the header)
  opens one box that finds records across the module and runs commands. Typed text searches
  items (code, name, barcode, GTIN), lots, purchase orders, goods receipts and suppliers in
  inventory; medications, open pharmacy orders and patients by MRN in pharmacy — ranked exact
  code first, then prefix, then contains, top 8 per kind. Enter opens the record: a router link
  inside the app, a plain navigation into the other module (marked with an external-link icon).
  Recent hits are remembered per module in the browser. One tab stop, `aria-activedescendant`
  drives the list, arrows/Home/End move, Escape closes; RTL through logical properties.
- Commands per app ("New purchase order", "Post an issue", "Start a cycle count", "Scan a
  barcode", "Dispensing board", "Controlled-drug register", …) match on label, id or keyword and
  are hidden from anyone lacking the permission to act on them.
- Backend: `GET /api/v1/search?q=&module=&perType=` (`GlobalSearchQuery`) runs every
  `ISearchProvider` of the module the caller may read — a kind the caller cannot list is never
  queried, so nothing leaks through a search box. Providers are an escaped LIKE on lower-cased
  columns (translates on Postgres and on the SQLite the tests use); facility scoping reaches
  through a document's warehouse or an order's pharmacy location via the module's own
  cross-facility permission. A new module adds providers in DI and nothing else.
- Files: `Features/Search/{GlobalSearch,InventorySearchProviders,PharmacySearchProviders}.cs`
  (new), `Controllers/SearchController.cs` (new), `DependencyInjection.cs` (8 providers), tests
  `Features/Shared/GlobalSearchTests` (5: permission filter, ranking + routes, case/escape/lot,
  facility narrowing, pharmacy MRN). Frontend: his-shared
  `ui/command-palette/{command-palette.models,command-palette.service,command-palette.component}.ts`
  + scss + spec (5), `provideCommandPalette()`, shell layout search button + palette;
  his-inventory `shared/inventory-commands.ts` + `app.config.ts`; his-pharmacy
  `shared/pharmacy-commands.ts` + `app.config.ts`, `patient-medications.page.ts` reads
  `?patientId=`; i18n en/ar `palette.*` in both apps. No migration.
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter
  "FullyQualifiedName~Search"` 24/24; `npx nx run-many -t lint test -p his-shared his-inventory
  his-pharmacy` (72 / 92 / 38 specs, lint clean); production builds his-inventory 661.75 kB, his-pharmacy 641.81 kB.

## HIS-062 · Pharmacy queue board: the dispensing pipeline as columns with SLA timers, drag and bulk actions · 2026-09-14

- Pharmacists can run the day from a board (`/queue/board`, toggled from the queue table and
  remembered per browser): one column per stage — New → Verifying → Preparing → Ready →
  Delivered — read off the order status, not a second state machine. A card shows patient,
  medication, priority, how long it has sat in its stage and the stage SLA for its priority; it
  turns red when the SLA is breached, the column header counts the late ones, and the board
  refreshes every 30 s while the tab is visible.
- Drag is the corresponding domain transition (`MoveQueueOrdersCommand`): New → Verifying starts
  the review, Preparing → Ready marks it prepared, a second drop on Ready marks it for pickup. A
  column that needs a decision the board cannot make is refused per order with the state
  machine's own words in a toast — Preparing needs a pharmacist's verification of the current
  order version, Delivered a finalized dispense, and nothing returns to New but an amendment. The
  same moves are buttons on each card, so the board is keyboard-operable without dragging.
- Multi-select → **Verify** (`BulkVerifyQueueOrdersCommand`: signs only orders with nothing in
  their safety context to read — mapped medication, no decision-support finding, no allergy on
  file, not controlled / high-alert / hazardous, no formulary approval or antimicrobial
  restriction, no open clarification, no LASA sibling, no stale parameter, and decision support
  available — everything else is refused to the review screen), **Mark ready**, and **Print
  labels** (the labels page walks the selected delivered orders with `?next=`).
- The stage clock is a new `PharmacyOrder.StatusChangedAt`, written in the one place a status
  changes and untouched by a priority re-grade or routing; every transition now takes its
  timestamp explicitly. Stage SLAs per priority live in `Pharmacy:QueueSla` (defaults: STAT
  5/10/15/15 min, urgent 15/30/45/60, routine 60/120/240/480; null = never late). The board is
  facility-scoped through the location's warehouse (unrouted orders stay visible everywhere;
  `pharmacy:orders:cross-facility:read` lifts it, seeded to Pharmacy Manager); moving cards is
  `pharmacy:orders:progress` (Pharmacist, Pharmacy Technician).
- Files: `Domain/Entities/Pharmacy/PharmacyOrder.cs` (StatusChangedAt, `at` on every transition),
  migration `20260914161131_AddPharmacyOrderStatusChangedAt` (backfilled from UpdatedAt/ReceivedAt),
  `Features/Pharmacy/Orders/PharmacyQueueBoardFeature.cs` (new: QueueStage/QueueStages,
  GetQueueBoardQuery, MoveQueueOrdersCommand, BulkVerifyQueueOrdersCommand, IPharmacyFacilityScopedQuery),
  `PatientParameterPolicy.cs` (QueueSlaOptions), `PharmacyDispensingController`
  (`GET pharmacy/orders/board`, `POST …/board/move`, `POST …/board/verify`), `IdentitySeeder`,
  callers in Dispense/Reversal/Return/Intake/Verification features; tests
  `PharmacyQueueBoardReadTests` (4, Postgres incl. the GROUP BY shape), `PharmacyQueueBoardTests` (4:
  drag refusal, transitions + stage clock, verified-then-preparing, bulk verify), Domain
  `PharmacyOrderTests` (+1); `docs/backend/Pharmacy/roles.md`. Frontend his-pharmacy:
  `queue/queue-board.page.{ts,scss,spec.ts}` (new; cdk drag-drop), `queue-view.{ts,spec.ts}` (new),
  `queue.page.ts` (view toggle + remembered redirect), `dispense-labels.page.ts` (`?next=` queue,
  route-reuse safe), `queue.models.ts`, `queue.service.ts`, `app.routes.ts`, i18n en/ar `board.*`,
  `queue.view*`, `labels.nextOrder`, `common.retry`.
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter
  "FullyQualifiedName~Queue|FullyQualifiedName~Dispens"` 70/70; Domain
  `~PharmacyOrder` 21/21; `npx nx run-many -t lint test build -p his-pharmacy
  --configuration=production` — 38/38 specs, lint clean, 639.07 kB initial.

## HIS-061 · Inventory dashboard v2: tiles that drill down, a days-of-cover heatmap and the alert feed · 2026-09-14

- The inventory dashboard now answers "what needs me today". Seven tiles — stock-outs, below
  minimum, expiring within 30 days, quarantined, open recalls, overdue purchase orders, pending
  receipts — each open the filtered list behind their number (`/warehouse-shortages`,
  `/expiring-stock?days=30`, `/quarantine`, `/recalls?status=Active`,
  `/purchase-orders?status=Approved&overdue=true`, `/asns?status=Announced`), and the recalls,
  ASN, purchase-order and expiring-stock lists honour those query parameters on arrival. A tile
  shows a skeleton until its count is known; at all-zero the page says so instead of drawing a row
  of zeros.
- A warehouse × category heatmap of days of cover (the HIS-052 figure grouped) sits beside the
  caller's last 20 inventory alerts (HIS-041), each with its deep link; a cell opens replenishment
  for that warehouse. Both respect facility context (HIS-031) because the queries are facility-scoped.
- Backend: `GetDashboardOverviewQuery` (`GET inventory/dashboard/overview`; three grouped reads —
  balances by item and status, expiring lots as one `DISTINCT`, overdue orders as one `EXISTS` —
  and the user's unread inventory alerts) and `GetCoverHeatmapQuery`
  (`GET inventory/dashboard/cover-heatmap`; `StockCoverReader` folded by warehouse × category, status
  judged against the longest lead time in the group). Shape test asserts the SQL groups rather than
  streams. The old five list-based counts (one page each, undercounting past a page) are gone.
- his-shared gains `gl-stat-tile` (label, count-or-skeleton, tone, route + queryParams, alert
  border only when a warning/danger tile has something in it) and `gl-heatmap` (CSS grid and
  tokens only, one tab stop, arrows/Home/End walk it, Enter/Space or click selects, "no data" hatched
  rather than zero, colour never the only signal). No chart library on this path.
- Files: `Features/Inventory/Dashboard/Queries/{GetDashboardOverview,GetCoverHeatmap}/*.cs`,
  `InventoryDashboardController.cs`, tests `StockCoverTests` (+2) and `ReportQueryShapeTests` (+1);
  `his-shared/src/lib/ui/{stat-tile,heatmap}/*` (+ index export),
  `his-inventory/src/app/dashboard/{dashboard.page.ts,dashboard.page.scss,dashboard-overview.ts (new),dashboard.models.ts,dashboard.service.ts}`
  + specs `dashboard.page.spec.ts`, `dashboard-overview.spec.ts`; `recall-list`, `asn-list`,
  `purchase-order-list`, `expiring-stock` pages read their tile query params; i18n en/ar
  `dashboard.tiles.*`, `dashboard.heatmap.*`, `dashboard.alerts.*`. No migration.
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter
  "FullyQualifiedName~Dashboard|FullyQualifiedName~StockCover|FullyQualifiedName~ReportQueryShape"`
  45/45; `npx nx run-many -t lint test -p his-shared his-inventory`; `npx nx build his-inventory
  --configuration=production` (see LOG for the bundle figure).

## HIS-059 · Pharmacy integration events enveloped into the outbox inside the transaction · 2026-09-14

- Every `Pharmacy.*` integration event — the dispense charge Billing invoices, the HIS-056
  reversal credit, the HIS-057 alerts and the rest — now has its `OutboxMessage` row written in the
  **same `SaveChanges` as the aggregate** that raised it, the guarantee inventory has had since
  HIS-049. A crash between commit and handler can no longer lose it; a rollback leaves no row.
- The HIS-049 seam became module-agnostic: `InventoryOutboxSavingChangesInterceptor` →
  `OutboxSavingChangesInterceptor`, driven by `IIntegrationEnvelopeSource` registrations
  (`InventoryEnvelopeSource`, `PharmacyEnvelopeSource`); `IInventoryOutboxStaging` /
  `IInventoryIntegrationPublisher` → `IOutboxStaging` / `IDomainEventOutboxPublisher` in
  `Application/Common/Integration/OutboxStaging.cs`. All 60 `*ToOutboxHandler`s (46 inventory,
  14 pharmacy) are one-liners; the pharmacy envelope shapes moved to
  `PharmacyIntegrationEnvelopes` so the interceptor and the fallback path cannot drift.
- The four alertable pharmacy events resolve their facility (location → warehouse) **after** the
  commit via a `FacilityResolver` on the staged envelope; the publisher writes it onto the row
  (`OutboxMessage.AssignFacility`) and into the in-process notification, so facility-specific
  alert rules keep working. A row that never reaches its handler is delivered group-wide by the
  dispatcher rather than lost.
- Files: `Common/Integration/OutboxStaging.cs` (new), `Persistence/Interceptors/OutboxSavingChangesInterceptor.cs`
  (renamed), `Domain/Entities/Integration/OutboxMessage.cs` (`AssignFacility`),
  `Features/Inventory/Integration/{InventoryIntegrationEnvelopes,InventoryDomainEventToOutboxHandlers}.cs`
  (`InventoryIntegrationPublisher.cs` removed), `Features/Pharmacy/Integration/{PharmacyIntegrationEnvelopes (new),PharmacyIntegrationEvents,PharmacyAlertIntegrationEvents}.cs`,
  both `DependencyInjection.cs`, tests `PharmacyOutboxInSameTransactionTests` (5) + the HIS-049/056/057
  tests repointed, `docs/backend/Pharmacy/OUTBOX-IN-TRANSACTION.md`. No migration. Billing/EMR/HR
  stay on the post-commit path (out of scope).
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test tests/GreenLand.Application.Tests
  -c Release --no-build --filter "FullyQualifiedName~Integration|FullyQualifiedName~Outbox|FullyQualifiedName~Pharmacy"`
  271/271.

## HIS-058 · A pharmacy role model, an orphaned-permission guard and GTIN check-digit validation · 2026-09-14

- A fresh install now seeds four pharmacy roles cut along the plan's separation of duties:
  **Pharmacy Technician** (prepares, delivers, prints labels, counts controlled drugs, compounds),
  **Pharmacist** (verifies, finalizes dispenses, records returns and interventions, counts, and is
  the independent release check on a preparation), **Pharmacy Manager** (catalogue, products,
  locations, formulary, substitution rules, formula authoring/publication, shortages, recalls,
  controlled-drug investigations, alert routing) and **Infection Control** (reads only). The full
  matrix is in `docs/backend/Pharmacy/roles.md`.
- Every `pharmacy:*` permission is now on a role or explicitly listed in
  `IdentitySeeder.IntentionallyUnassignedPharmacyPermissions` with its reason — the HIS-055
  stale-parameter override and the HIS-056 dispense reversal stay per-person grants. A guard,
  `PharmacyRoleModelTests`, mirrors the inventory one: orphaned codes fail the build; no role
  holds both halves of prepare/release, count/investigate or author/release; only the Pharmacist
  verifies and finalizes; pharmacy roles carry nothing outside the module except the shared
  alert-rules page; seeding twice is idempotent and leaves a site-defined role alone.
- `SaveMedicationProductCommand` refuses a GTIN whose GS1 check digit is wrong (8/12/13/14
  digits via `Gs1CheckDigit.NormaliseGtin`); an invalid one used to be stored and made the
  dispense label drop AI (01) silently.
- Files: `Persistence/Seed/IdentitySeeder.cs` (roles, unassigned list, cross-module allowance;
  `PharmacyPermissions` made internal for the guard), `Features/Pharmacy/MedicationCatalog/MedicationProductFeature.cs`
  (validator rule), tests `Features/Pharmacy/PharmacyRoleModelTests.cs` (10 cases) and
  `MedicationConceptHandlerTests.cs` (+10 GTIN cases), `docs/backend/Pharmacy/roles.md`. No
  migration; no frontend change (the permission gates already exist).
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test tests/GreenLand.Application.Tests
  -c Release --no-build --filter "FullyQualifiedName~RoleModel|FullyQualifiedName~Seeder|FullyQualifiedName~MedicationProduct"`
  47/47.

## HIS-057 · Pharmacy alerts reach the responsible people through the shared alert rules · 2026-09-13

- When a **recall follow-up** is created, a **restricted or approval-required antimicrobial** enters
  the queue (on intake, or when a pharmacist maps an unresolved order onto one), a **shortage is
  declared** or a **controlled-drug discrepancy opens**, the role the alert rules name at that
  facility receives a Workflow notification with a deep link — the same routing inventory alerts
  got in HIS-041, now one catalogue and one handler for both modules.
- `InventoryAlertCatalog` became the shared `Features/Alerting/AlertCatalog` (events tagged
  `Inventory` or `Pharmacy`, titles, deep links) and `InventoryEventToNotificationHandler` became
  `AlertEventToNotificationHandler` (catalogue-driven; inventory keeps its inbox source and
  `inventory-alert` category, pharmacy gets `pharmacy-alert`). Rules stay `InventoryAlertRule`
  rows keyed by event type + facility + role; a facility rule replaces the group-wide one. Pharmacy
  envelopes now carry `FacilityId`, resolved from the pharmacy location's warehouse, so the
  override is real for pharmacy.
- Four new domain events raised by the aggregates and enveloped to the outbox:
  `Pharmacy.Recall.FollowUpCreated.v1`, `Pharmacy.Order.RestrictedAntimicrobialRequested.v1`,
  `Pharmacy.Shortage.Declared.v1`, `Pharmacy.ControlledDrug.DiscrepancyOpened.v1`.
- Defaults: two new baseline roles, **Pharmacy Manager** (pharmacy governance reads/manage, plus the
  shared alert-rules page) and **Infection Control** (stewardship oversight); the rule seeder gives
  every pharmacy event a group-wide rule for the manager and adds Infection Control for the recall
  and antimicrobial ones. New permission `pharmacy:alerts:read`.
- Frontend: the his-inventory **Alert rules** page offers both catalogues grouped by module (create
  picker and filter) and shows a module column; his-pharmacy gets a **Notify** indicator
  (`his-pharmacy-notify-indicator`) on the recall follow-ups section and beside a restricted
  antimicrobial on the order review page, reading `GET pharmacy/alerts/recipients` — the roles the
  rules route to and how many active people that reaches, or "Nobody notified". i18n en/ar.
- Files: `Features/Alerting/{AlertCatalog,AlertEventToNotificationHandler}.cs`,
  `Features/Inventory/Alerting/AlertRuleFeature.cs` (module on DTOs),
  `Features/Pharmacy/Integration/PharmacyAlertIntegrationEvents.cs` (+ types in
  `PharmacyIntegrationEvents.cs`), `Features/Pharmacy/Alerting/PharmacyAlertRecipientsFeature.cs`,
  `Domain/Events/Pharmacy/PharmacyDomainEvents.cs`, `RecallFollowUp`, `MedicationShortage`,
  `ControlledDrugDiscrepancy`, `PharmacyOrder.RaiseRestrictedAntimicrobialRequested`,
  `PharmacyOrderIntake`, `ResolveOrderMedicationCommandHandler`, `IdentitySeeder`,
  `InventoryAlertRuleSeeder`, `PharmacyAlertsController`; frontend `his-inventory/alert-rules/*`,
  `his-pharmacy/shared/{pharmacy-alerts.service,notify-indicator.component}.ts`, recalls and
  order-review pages. No migration.
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter
  "FullyQualifiedName~Alert|FullyQualifiedName~Recall|FullyQualifiedName~Antimicrobial"` 96/96
  (7 new in `PharmacyAlertRoutingTests`: rule match → notification with the recall deep link, no
  rule → silence, facility override, the four aggregates raise, envelope carries the facility, seeder
  defaults, recipients query mirrors the handler); role-model guards 32/32;
  `npx nx run-many -t lint test -p his-inventory his-pharmacy` (83 + 30 specs).

## HIS-056 · Reverse a dispense as a correction · 2026-09-13

- A pharmacist with `pharmacy:dispense:reverse` can **reverse a finalized dispense** from the
  order review page inside a configurable window (`Pharmacy:DispenseReversalWindowHours`, default
  24 h) when nothing was administered: a reason is mandatory, controlled medication needs a witness,
  and the dispense then reads "Reversed (correction) by … reason …" in its history.
- The whole dispense is undone, never part of it (that is a return): stock goes back to the issuing
  pharmacy through a **paired Inventory reversal on the same lot** — a positive adjustment linked to
  the issue by `ReversalOfTransactionId`, valued at the cost the issue carried, so FEFO and the
  valuation both read "this never left"; the order reopens for the reversed quantity; Billing gets
  `Pharmacy.DispenseLine.ChargeReversed.v1` per line keyed by the same line id as the charge, plus
  the header `Pharmacy.Dispense.Reversed.v1`; the controlled-drug register gets a witnessed
  `ReturnReceived` entry linked to the issue entry it undoes.
- Refused with a specific code when: the window has passed (`Dispense.ReversalWindowExpired`), a
  dose was given from it (`Dispense.Administered`), the order was compounded
  (`Dispense.CompoundedNotReversible`), part of it was already returned, a controlled line has no
  witness or the pharmacist names themselves (`Dispense.WitnessRequired`), or it was reversed
  already (`Dispense.AlreadyReversed` — and the ledger side is replay-safe by source key).
- Files: `Domain/Entities/Pharmacy/Dispense.cs` (`ReversedAt/ReversedByUserId/ReversalWitnessUserId/ReversalReason`,
  `MarkReversed(by, reason, at, witness)`, `RaiseLineChargeReversed`), `Domain/Events/Pharmacy/PharmacyDomainEvents.cs`
  (two events), `Features/Pharmacy/Dispensing/DispenseReversalFeature.cs` (command, validator,
  handler, DTOs), `Features/Pharmacy/Integration/PharmacyIntegrationEvents.cs` (types + outbox
  handlers), `Features/Inventory/Common/InventoryStockGateway.cs` (`ReverseIssueAsync`),
  `Features/Pharmacy/ControlledDrugs/ControlledDrugRegistrar.cs` (`RecordDispenseReversalAsync`),
  `PharmacyOptions.DispenseReversalWindowHours`, `DispenseDto` reversal fields, `IdentitySeeder`
  permission, `PharmacyDispensesController` `POST pharmacy/dispenses/{id}/reverse`; frontend
  `his-pharmacy` `order-review.page.ts` (Reverse action, status line, reason + witness dialog),
  `dispense-reversal.ts`, `queue.models.ts`, `queue.service.ts`, i18n en/ar `reversal.*`.
- Migration: `20260913114535_AddDispenseReversalCorrection` (four nullable columns on
  `pharmacy.Dispenses`, two FKs to `shared.AppUsers`).
- Verified: `dotnet build GreenLand.slnx -c Release`; `dotnet test tests/GreenLand.Application.Tests
  --filter "FullyQualifiedName~Dispens|FullyQualifiedName~ControlledDrug"` 63/63 (7 new in
  `DispenseReversalTests`: happy path restores stock on the lot and reopens the order, events keyed
  like the charge, idempotent second call, administered refused, window expired + configurable,
  controlled without witness refused / with witness posts the register entry, compounded refused);
  `GreenLand.Domain.Tests` DispenseTests 12/12; `npx nx run-many -t lint test -p his-pharmacy`
  (27 specs, 4 new in `order-review-reversal.spec.ts`).

## HIS-054 · Unit-dose cycle fill: the doses a ward needs in the next N hours, filled as one batch · 2026-09-13

- A new **Cycle fill** page in pharmacy: pick a ward, a pharmacy and a window (default 24 h) and the
  proposal lists every dispensable inpatient order on the ward with the doses scheduled in the window
  on the eMAR, what the ward already holds (delivered fills less doses given less returns) and the
  difference to send, with the FEFO lot and the available stock. Controlled and high-alert
  medications are listed with the reason they are not filled by the cycle (they keep the
  double-check path), as are orders with no product or no stock.
- One **Fill cycle** action creates a partial fill per accepted line through the existing
  `FinalizeDispense` path (stock issue, lot rules, controlled register and the order's dispensed
  quantity unchanged) inside one transaction — a refused line fails the batch — under one manifest
  named by ward and window start (`CF-<ward>-<yyyyMMddHHmm>`), and, when a receiving nurse is picked,
  marks every fill delivered. The manifest (§12) comes back and prints. Executing the same proposal
  again returns the fills it already made and issues nothing more; the endpoint is also `[Idempotent]`.
- API: `GET /api/pharmacy/cycle-fill/proposal?wardId&pharmacyLocationId&windowHours`,
  `POST /api/pharmacy/cycle-fill`. Permissions: the existing `pharmacy:dispensing:read` / `:dispense`.
- Tests (6): planner maths (on-ward, proposed, manifest key), proposal with a dose already delivered,
  controlled exclusion, execution creates N fills + one delivery and the next proposal sees the ward
  supplied, idempotent replay, controlled line refused before any fill; page spec (4).
- Files: `Features/Pharmacy/Dispensing/CycleFillFeature.cs` (new), `Controllers/Pharmacy/PharmacyDispensingController.cs`
  (`CycleFillController`), `tests/Pharmacy/CycleFillTests.cs`; frontend `queue/cycle-fill.page.{ts,scss,spec.ts}`,
  `queue.{models,service}.ts`, `app.routes.ts`, `pharmacy-nav.component.ts`, i18n en/ar. No migration.
- Verify: `dotnet build` OK; `dotnet test … --filter ~CycleFill|~Dispensing` 32/32;
  `nx run-many -t lint test -p his-pharmacy` 23/23; production build OK.

## HIS-055 · Verification sees the patient: weight, renal and hepatic function with a staleness policy · 2026-09-13

- The order-review screen has a **Patient parameters** card: age (paediatric flagged), sex, weight,
  height, BSA, serum creatinine or reported clearance, an estimated creatinine clearance
  (Cockcroft–Gault, labelled as an estimate — the system still calculates no dose), and the latest
  hepatic results (ALT, AST, bilirubin, ALP, GGT) with abnormal flags — each with its age and a
  green / amber / red badge, and the ones this order needs outlined.
- A configured **staleness policy** (`Pharmacy:ParameterMaxAge` — weight 7 d adult / 1 d paediatric,
  creatinine 3 d, hepatic 30 d, paediatric under 18; defaults on `PharmacyOptions`, exposed to the
  UI) decides what verification may lean on: a medication flagged `RequiresRenalAdjustment` needs a
  fresh weight and creatinine, `RequiresHepaticAdjustment` a fresh liver result, and any child a
  weight from the last day. A missing or older value blocks a Verified outcome with
  `PharmacyVerification.ParametersStale` (clarifications, holds and rejections are not gated).
- The documented override: `pharmacy:verify:override-stale-parameters` (catalogued, granted to no
  role) plus a reason of 10–500 characters; the override is recorded as an overridden
  `MonitoringRequired` finding on the verification (what was stale, who accepted it, why) and in the
  audit summary. The UI shows the block banner with the reasons and, for a holder of the permission,
  the override dialog that arms the reason for the next verification.
- `PreparationClinicalContext.IsFreshAt` now delegates to a static `IsFresh` so the chart's own
  values are judged by the same rule; the chart is read the way the compounding reader reads it.
- Tests: policy (6: unflagged adult, renal fresh + CrCl, stale/missing block, paediatric day-old
  weight, hepatic, hospital's own limits); gate (4: fresh verifies and the context shows the card,
  stale blocks but not a clarification, override needs permission + reason and records both, the
  validator); page spec (4) with the helper module.
- Files: `Features/Pharmacy/Verification/PatientParameterPolicy.cs` (new), `VerificationFeature.cs`
  (context + command + handler), `Domain/.../PreparationClinicalContext.cs`, `Program.cs` (options
  binding), `IdentitySeeder.cs`, `GreenLand.Application.csproj` (Microsoft.Extensions.Options);
  frontend `queue/order-review.page.{ts,scss}`, `patient-parameters.ts`, `queue.models.ts`,
  `order-review-parameters.spec.ts`, i18n en/ar. No migration.
- Verify: `dotnet build` OK; `dotnet test … --filter ~Verif|~ChartParameters|~PharmacyQueue` (+ the
  pipelines that verify orders) 62/62; `nx run-many -t lint test -p his-pharmacy` 19/19; production
  build OK.

## HIS-053 · Dispense labels with a GS1 DataMatrix the ward can scan · 2026-09-13

- From the pharmacy queue (dispensed orders) and the order review's dispense history, **Print labels**
  opens a print view with one label per dispense line: patient name + MRN, generic name (en/ar),
  strength, dose form, brand, dose / frequency / route, the prescriber's instruction, quantity, lot,
  expiry, beyond-use date for a compounded preparation, and the HIGH ALERT / LASA / CONTROLLED /
  refrigerate / substituted markers — at the template's size (62 × 29 mm default, 100 × 50 mm),
  RTL-aware, browser print with `@media print` keeping only the labels.
- The label's GS1 DataMatrix encodes `(01)GTIN (17)expiry (10)lot (21)serial`. The serial is
  `DISP-2026-000123/02` — dispense number + line ordinal — because AI 21 allows 20 characters and a
  GUID does not fit; a product or item without a valid GTIN gets `(91)serial` alone (GS1 lets 10/17/21
  exist only beside 01, and the encoder enforces it). `POST /api/pharmacy/scan` resolves the payload,
  the element string or the bare serial to the dispense line and warns when the scanned lot or expiry
  disagrees with the record or the lot has expired.
- `GET /api/pharmacy/dispenses/{id}/labels?lines=&templateId=` returns render-ready JSON; permission
  `pharmacy:dispense:label` (catalogued, granted to no baseline role like the rest of pharmacy).
  `LabelTemplate` needed no new column: the dispense kind is the existing `PatientLabel` purpose,
  seeded on every boot with the two sizes when none exists (`PharmacyLabelTemplateSeeder`).
- `Gs1Parser` learned AI 91 (`InternalReference`); `bwip-js` added to the frontend for the encoder.
- Tests: GS1 compose ⇄ parse round-trip, no-GTIN case, label JSON for a fixture dispense (every field),
  line/template narrowing, scan resolution (payload, element string, serial, `]d2` prefix), mismatch
  warnings, seeder idempotence (7 backend); print page spec (5: default lines, template switch, queue
  entry picks the latest live dispense, no-template message, DataMatrix SVG).
- Files: `Features/Pharmacy/Dispensing/DispenseLabelFeature.cs` (new), `Domain/.../ItemBarcode.cs`
  (AI 91), `Persistence/Seed/PharmacyLabelTemplateSeeder.cs` (new), `IdentitySeeder.cs`, `Program.cs`,
  `Controllers/Pharmacy/PharmacyDispensingController.cs`; frontend `queue/dispense-labels.page.{ts,scss,spec.ts}`,
  `dispense-label-code.ts`, `queue.{models,service}.ts`, `queue.page.ts`, `order-review.page.ts`,
  `app.routes.ts`, i18n en/ar, `package.json`. No migration.
- Verify: `dotnet build` OK; `dotnet test … --filter ~Label|~Gs1|~Dispens` 55/55 (+ Domain GS1 41/41);
  `nx run-many -t lint test build -p his-pharmacy --configuration=production` 15/15, build OK.

## HIS-052 · Days of cover on the shortage board and the replenishment page · 2026-09-13

- Every medication on the pharmacy shortage board and every par level / suggestion on the inventory
  replenishment page now shows **days of cover** (available stock over the last 30 days' daily
  issues) and the supplier's **measured lead time** (median order-to-receipt days over 180 days),
  with a traffic light: red when the shelf empties before an order placed today could arrive, amber
  when it arrives with less than one more lead time to spare, green otherwise; a dash when nothing was
  issued (stock that is not moving is not running out).
- One reader, `StockCoverReader`, behind both: three grouped SQL queries (balances, windowed issues,
  order-to-receipt days with the date arithmetic in the database) and the arithmetic in
  `StockCoverMath`. `GET /inventory/replenishment/stock-cover?warehouseId&itemIds&windowDays`
  (`GetStockCoverQuery`, facility-scoped, `inventory:parlevels:read`); the pharmacy board reads it
  through `IInventoryStockGateway.GetStockCoverAsync` and sums over the medication's products and
  locations — no second calculation.
- Patient consumption (HIS-034) is already an `Issue` ledger row, so it is counted once; returns and
  transfers out are not consumption and are excluded.
- Shortage board: "Cover" and "Lead time" columns, sortable, rows without a figure last either way.
  Replenishment page: the same two columns on par levels, cover on suggestions. i18n en/ar in both apps.
- Tests: `StockCoverMathTests` (cover, thresholds, median), `StockCoverQueryTests` (Postgres: window,
  returns/transfers excluded, median lead time, status, gateway parity), a `ReportQueryShapeTests`
  case printing the grouped SQL, two shortage-board cases (with issues + a receipt; with nothing
  issued), a board page spec (sorting) and a helper spec. `ShortageAndRecallPipelineTests` moved to
  Postgres (the cover window is a DateTimeOffset comparison SQLite cannot translate).
- Files: `Features/Inventory/Replenishment/Queries/GetStockCover/GetStockCoverQuery.cs` (new),
  `Inventory/Common/InventoryStockGateway.cs`, `Pharmacy/Shortages/MedicationShortageFeature.cs`,
  `Controllers/Inventory/ReplenishmentController.cs`; frontend `replenishment.{models,service,page}.ts`
  + `stock-cover.ts`, `shortages/shortage-board.page.ts` + `shortage.models.ts` + `stock-cover.ts`.
  No migration.
- Verify: `dotnet build` OK; `dotnet test … --filter ~StockCover|~Shortage|~ReportQueryShape` 51/51;
  `nx run-many -t lint test -p his-inventory his-pharmacy` 82/82 + 10/10; both production builds OK.

## HIS-049 · Inventory outbox rows are written with the aggregate · 2026-09-12

- A committed inventory write can no longer lose its integration event. `InventoryOutboxSavingChangesInterceptor`
  (registered before the domain-event dispatch interceptor) adds the `OutboxMessage` row to the
  change tracker in `SavingChanges`, so it goes to the database in the same statement batch as the
  aggregate and commits or rolls back with it.
- What was actually wrong: the old post-commit handlers *added* the row but nothing saved it —
  `UnitOfWork` commits without a final `SaveChanges`. Audited commands got the row saved by the
  audit behaviour's own save, by accident; the system-dispatched sweeps and RFID ingestion lost
  every event they raised, no crash required.
- The 46 envelope shapes moved into `InventoryIntegrationEnvelopes` (one function per event, one
  table); the handlers are one line each and hand the event to `IInventoryIntegrationPublisher`,
  which delivers in-process and marks the staged row — or, when nothing was staged, builds the
  envelope and takes the old path (the fallback for events raised outside a tracked aggregate).
- Tests (`InventoryOutboxInSameTransactionTests`, production wiring on SQLite): same-SaveChanges
  proof via a counting interceptor; rolled-back transaction leaves no row; no second row on a later
  save; the fallback still stages a row; handler set ⇔ envelope table.
- Files: `Features/Inventory/Integration/{InventoryIntegrationEnvelopes,InventoryIntegrationPublisher}.cs`
  (new), `InventoryDomainEventToOutboxHandlers.cs` (rewritten), `Persistence/Interceptors/InventoryOutboxSavingChangesInterceptor.cs`
  (new), both `DependencyInjection.cs`, `docs/backend/Inventory/OUTBOX-IN-TRANSACTION.md`. No
  migration.
- Not covered, for the owner: Billing, EMR, HR and Pharmacy keep the post-commit path and share the
  exposure.
- Verify: `dotnet build GreenLand.slnx -c Release`; `dotnet test … --filter ~Integration|~Outbox|~Alerting`
  — result in `.control/LOG.md`.

## HIS-048 · CI builds the deploy's two images on every push · 2026-09-12

- A third `ci.yml` job, `images`, runs after the backend and frontend jobs are green and builds both
  images exactly as `deploy.yml` does — `greenland-his-api` from `backend/src/Presentation/GreenLand.API/Dockerfile`
  with context `backend`, `greenland-his-frontend` from `frontend/` — including the deploy's
  domain substitution in every `environment.ts` (with a throwaway host). A Dockerfile, base-image
  or packaging error on a feature branch now fails the push's check instead of the merge's deploy.
- Buildx with a GitHub Actions layer cache per image; nothing is pushed, saved or tagged for the
  server.
- Smoke: the API image is started once with `ASPNETCORE_ENVIRONMENT=Production` and no connection
  string and must stop within 60 s logging the startup fatal — proof that configuration validation
  runs inside the image and that a misconfigured container does not sit there serving nothing.
  `Program.cs` logs the fatal and exits 0, so the log line is the check (a non-zero exit would be a
  small app change for a later task).
- Files: `.github/workflows/ci.yml`, `README.md`. No app code; `deploy.yml` untouched.
- Verify: `dotnet build GreenLand.slnx -c Release` OK locally (no code change); the run on this push
  is the proof — URL in `.control/LOG.md`. GitHub Actions for the account is out of budget at the
  time of writing, so the first run may show the billing failure rather than the job.

## HIS-047 · Postgres test fixture without the CREATE DATABASE timeouts · 2026-09-12

- The `Npgsql TimeoutException` on `CREATE DATABASE … TEMPLATE` that every long `~Inventory` run
  reported (17 in HIS-001, 4 in HIS-036, 1–2 in most tasks since) is gone, and the run is faster:
  **907/907 in 17 m 47 s** with no timeouts and no leftover databases, against 29.5 min with 4
  timeouts before.
- How: test databases are cloned ahead of time by a warm pool (min(cores, 4) ready, at most two
  clones in flight, refilled the moment one is taken) with `STRATEGY FILE_COPY`, so each clone syncs
  its own files on the pool's thread and leaves nothing for a later checkpoint; used databases are
  dropped one at a time in the background straight after their test. The server log of the five
  measured runs is in `docs/backend/Inventory/TESTING-WITH-POSTGRES.md` — the WAL_LOG default plus
  drops in batches produced a 385 s checkpoint and 780,000 file syncs; the final shape synced
  9,735.
- Timeouts that fit the disk: 180 s command timeout on the maintenance and test connections, 60 s
  connection-open timeout on the test connections.
- Leftovers cannot pile up: names carry their creation time, a startup sweep drops only databases older
  than an hour (a concurrent run's pool is unconnected by design and must survive), drops use
  `WITH (FORCE)` with a retry, and the queued drops, the pool and the template are dropped at the end
  of the assembly's run by `PostgresAwareTestFramework` — `AppDomain.ProcessExit` and framework
  disposal were both measured too late (cut off within 2 s). `ReportQueryShapeTests` never disposed
  its fixture (five leaked databases per run, hidden by the old sweep) — fixed.
- Files: `tests/GreenLand.Application.Tests/TestDoubles/PostgresFixture.cs`, new
  `TestDoubles/PostgresAwareTestFramework.cs`, `Features/Inventory/Reports/ReportQueryShapeTests.cs`
  (Dispose), `docs/backend/Inventory/TESTING-WITH-POSTGRES.md`, new `docs/backend/testing.md`. No
  production code, no migration, no assertion changed; CI unchanged.
- Verify: three consecutive detached `dotnet test … --filter ~Inventory` runs on the final code —
  timings and counts in `.control/LOG.md`.

## HIS-046 · Manual ledger postings obey the lot rules · 2026-09-12

- An outbound posting on the ledger page (issue, consumption, transfer out) that names a lot is now
  refused when the lot does not exist for the item (`InventoryTransaction.LotNotFound` — no phantom lot
  is created any more), when the lot's stock at that warehouse/location is not Available or the lot is
  recall-blocked (`LotNotAvailable`, with what is held where), when the lot alone does not cover the
  quantity (`InsufficientStock`, per lot), or when the lot has expired (`LotExpired`).
- Issuing from an expired lot is possible only with the new permission `inventory:ledger:issue-expired`
  (granted to no role) **and** a written reason of at least 10 characters; the audit row's summary
  says "EXPIRED LOT OVERRIDE: <reason>". The permission is on the seeder's intentionally-unassigned list
  (`IdentitySeeder.IntentionallyUnassignedInventoryPermissions`), which the role-model guard checks — CI
  caught the omission on the first green-frontend run.
- Clinical consumption (EMR / theatre / lab) now applies the same lot rules pharmacy already did:
  unknown, recalled or expired batches are refused before anything is deducted.
- The ledger page words the three refusals for the person posting (en/ar), keyed by the API error code.
- Files: `PostInventoryTransactionCommand{,Handler,Validator}.cs`, `PatientConsumptionFeature.cs`,
  `IdentitySeeder.cs`, `ManualPostingLotRulesTests.cs` (7), `PatientConsumptionTests.cs` (+1),
  `his-inventory` `ledger.page.ts`, `public/i18n/{en,ar}.json`.
- No migration.
- Verify: `dotnet build GreenLand.slnx -c Release` OK; `dotnet test … --filter ~PostInventoryTransaction|~Ledger|~Consumption` 115/115; `npx nx lint/test his-inventory` OK, 79/79.

## HIS-045 · Audit trail for procurement, adjustments and master data · 2026-09-12

- Every inventory command now writes an activity-log row: the 62 that did not — the whole purchase
  order, requisition, RFQ and quotation lifecycle, the adjustment chain, cycle-count start/record/
  cancel, and every item / category / tag / unit / conversion / manufacturer / supplier / supplier-item
  / warehouse-location create, update and activate — carry `IAuditableAction` with a summary that says
  what happened ("Purchase order … submitted for approval", "Item tag … deactivated").
- Three rows carry the figure an auditor wants: approving a purchase order logs the net total,
  currency, supplier and line count; posting an adjustment logs lines, net quantity and value impact;
  awarding quotation lines logs the lines awarded and their value (`IAuditSummaryProvider`, read after
  the handler ran). `IAuditableAction.Summary` lets any command state its own line.
- A guard (`InventoryAuditCoverageTests`) admits only three documented exemptions: the two
  scheduler-dispatched sweeps and RFID read ingestion (device traffic).
- The activity log page shows the new action codes as words (`auditLog.actions.*`, en/ar), the raw
  code in the tooltip and as the fallback.
- Files: `Common/Messaging/IAuditableAction.cs`, `Common/Behaviors/AuditLoggingBehavior.cs`, 62 command
  records under `Features/Inventory/**`, `tests/.../InventoryAuditCoverageTests.cs`,
  `InventoryAuditSummaryTests.cs`, `docs/backend/Inventory/audit-coverage.md`,
  `his-inventory` `audit-log.page.ts`, `public/i18n/{en,ar}.json`.
- No migration.
- Verify: `dotnet build GreenLand.slnx -c Release` OK; `dotnet test … --filter ~Audit|~PurchaseOrder|~Adjustment` 130/130 (two PostgresFixture timeouts re-run green); `npx nx test his-inventory` 79/79.

## HIS-044 · CI for every branch · 2026-09-12

- Every push touching `backend/**` or `frontend/**` now gets a GitHub check (`.github/workflows/ci.yml`):
  backend Release build, Domain + API tests and the `~Inventory` Application tests against a
  `postgres:18` service container (the fixture's `GREENLAND_TEST_POSTGRES`), TRX results uploaded as an
  artifact; frontend `his-shared` + `his-inventory` lint, unit tests and production build. One run per
  branch at a time; a newer push cancels the older.
- Manual runs (`workflow_dispatch`, "full tests" on by default) also run the whole Application suite.
- New root `README.md` with the CI badge; `deploy.yml` untouched.
- Files: `.github/workflows/ci.yml`, `README.md`.
- No migration; no code change.
- Verify: `dotnet build GreenLand.slnx -c Release` OK locally (unchanged code); the run on this push is the proof — URL in `.control/LOG.md`.
- What the first runs found, all fixed under this task: the frontend job needs Node 24 / npm 11 (npm 10 read
  the lock as out of sync); the cold-chain "latest reading" query picked by v7 GUID id, which is random
  inside one millisecond — now by `ReadingAt`; and the HIS-046 permission was missing from the seeder's
  intentionally-unassigned list. Green run: https://github.com/MabaProgramaing/HIS/actions/runs/34708357671
  (backend 29 min: 20 min build, Domain 1699 + API 22 + `~Inventory` 902 in 7 m 15 s, zero fixture timeouts).

## HIS-042 · Facility scoping on writes · 2026-09-12

- A facility-bound user can no longer post, receive, transfer, order, count, reserve, return, adjust,
  dispose, pick or configure against another facility's warehouse — or drive another facility's
  document (approve its order, void its receipt, complete its count …) — by naming an id the nav
  never showed them. The write is refused with the same `Warehouse.NotFound` / `<Kind>.NotFound` the
  reads give; users with the cross-facility permission are untouched.
- `WarehouseScopeBehavior` after authorization, two markers (`IWarehouseScopedCommand`,
  `IDocumentScopedCommand` + `ScopedDocumentKind`), one `DocumentPlacementResolver` for 27 document
  kinds; 120 inventory commands marked; a guard test with no exemption set.
- Files: `Common/Behaviors/WarehouseScopeBehavior.cs`, `Features/Inventory/Common/WarehouseScope.cs`,
  `DependencyInjection.cs`, 120 command records under `Features/Inventory/**`,
  `tests/.../Reports/InventoryWriteFacilityScopeTests.cs`, `docs/backend/Inventory/FACILITY-SCOPING.md`.
- No migration.
- Verify: `dotnet build GreenLand.slnx -c Release` OK; `dotnet test … --filter ~FacilityScope|~WarehouseScope` 54/54.

## HIS-043 · Supplier scorecard: the per-supplier fold runs in SQL · 2026-09-12

- The supplier scorecard no longer loads every order line, schedule, receipt, receipt line,
  discrepancy, inspection and inspection line of the period into memory to fold per supplier. Each
  measure is one grouped query returning a row per supplier; on-time / late / average delay compare the
  receipt's UTC calendar day with the latest due date of its order and take the difference in days —
  all in the database (`CAST(… AT TIME ZONE 'UTC' AS date)`, `max(COALESCE(ConfirmedDate, RequestedDate))`,
  `count(*) FILTER (WHERE …)`, date subtraction). The figures are unchanged.
- Files: `Features/Inventory/SupplierPerformance/SupplierScorecardFeature.cs` (handler body),
  `ReportQueryShapeTests.cs` (+1: prints and checks the fold's SQL), new `ScorecardFoldParityTests.cs`
  (seeds on-time/late/unscheduled/voided/out-of-period orders, discrepancies, a cold-chain failure,
  open and completed returns for two suppliers and asserts record-equality with the previous
  in-memory fold, ported into the test).
- No migration; formula and the Draft-inspection counting rule untouched.
- Verify: `dotnet build GreenLand.slnx -c Release` OK; `dotnet test … --filter ~Scorecard|~ReportQueryShape` 24/24 (18 existing scorecard tests unchanged and green).

## HIS-041 · Inventory alert rules: commands, endpoint, seed and the "Alert rules" page · 2026-09-12

- An inventory administrator can now decide who is told about each of the seven alertable events —
  low stock, expiring stock, temperature excursion, recall, minimum shelf life, receipt discrepancy,
  kanban bin empty — per role, group-wide or per facility; switch a rule off; delete it. Until now no
  rule could be created, so every inventory alert was silent by construction.
- A fresh install alerts somebody: on startup, each alertable event without any rule gets one
  group-wide rule for the **Inventory Controller** role (idempotent; a decision already made — even a
  switched-off or deleted rule — is left alone).
- New permissions `inventory:alert-rules:read` / `:manage`, granted to Inventory Controller.
- API: `GET/POST /api/v1/inventory/alert-rules`, `GET …/catalog` (events, roles, facilities),
  `POST …/{id}/active`, `DELETE …/{id}`; a duplicate (event, facility, role) is 409.
- Files: `Features/Inventory/Alerting/AlertRuleFeature.cs`, `InventoryAlertCatalog.cs` (`EventTypes`),
  `Persistence/Seed/InventoryAlertRuleSeeder.cs`, `IdentitySeeder.cs`, `Program.cs`,
  `Controllers/Inventory/InventoryAlertRulesController.cs`, `AlertRuleTests.cs`;
  `his-inventory/src/app/alert-rules/*` (page, service, models, specs), `routes/alert-rules.routes.ts`,
  nav group "Settings", i18n `alertRules.*` en/ar.
- No migration (`InventoryAlertRules` table already existed).
- Verify: backend `~AlertRule|~Alerting` 19/19; his-inventory lint OK, 79/79, production build OK (659.00 kB).

## HIS-040 · Close the last facility-scope and permission holes · 2026-09-12

- A facility-bound user can no longer read another site's stock balances, availability, overview,
  issues, expiry, shortages, aging, turnover, KPIs, consumption, reservation coverage, pick
  suggestions, procedure demand, bin lists or putaway suggestions by naming a warehouse id: sixteen
  warehouse-bearing queries are facility-scoped; a required warehouse outside the caller's facility
  answers the same `Warehouse.NotFound` an unknown id gets.
- The expiring-stock report requires `inventory:reports:read` (it carried no permission at all).
- Two guards with no exemption set: every inventory query with a warehouse property is scoped, and
  every inventory request carries a permission — or `ISystemDispatchedRequest` for the two commands
  the hosted services send with no caller.
- Files: `Features/Inventory/Common/FacilityScope.cs` (`ContainsWarehouseAsync`), the sixteen query/handler
  files, `Common/Messaging/ISystemDispatchedRequest.cs`, `InventoryListFacilityScopeTests.cs`,
  `GetTopConsumedItemsQueryHandlerTests.cs`, `docs/backend/Inventory/FACILITY-SCOPING.md`.
- No migration.
- Verify: `dotnet build GreenLand.slnx -c Release` OK; `dotnet test … --filter ~FacilityScope|~Authorization|~ExpiringStock|~StockBalance` 76/76.
