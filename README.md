# GreenLand HIS

[![CI](https://github.com/MabaProgramaing/HIS/actions/workflows/ci.yml/badge.svg?branch=inventory)](https://github.com/MabaProgramaing/HIS/actions/workflows/ci.yml)

Hospital information system: `backend/` (.NET 10, EF Core, PostgreSQL) and `frontend/` (Angular 22
Nx workspace — `his-shared` plus one application per module).

- Development rules every contributor follows: [CLAUDE.md](CLAUDE.md).
- What changed, per task: [CHANGELOG.md](CHANGELOG.md).
- Inventory module notes: [docs/backend/Inventory/](docs/backend/Inventory/) and
  [docs/frontend/his-inventory/](docs/frontend/his-inventory/).

Every push runs `.github/workflows/ci.yml`: a Release build with the Domain, API and inventory
Application tests against a PostgreSQL service; lint / unit tests / production build for
`his-shared` and `his-inventory`; then both images the deploy ships (`greenland-his-api`,
`greenland-his-frontend`) are built exactly as `deploy.yml` builds them, with a layer cache, and
the API image is started once with no configuration to prove it stops with the configuration error
instead of serving. Nothing is pushed. Run it manually with "full tests" to cover every module's
Application tests.

## Deploying

A push to `main` runs `.github/workflows/deploy.yml`: a `build` job produces the two images, a
`deploy` job on the self-hosted runner (the production box) loads them and restarts the compose
stack, then probes Postgres, `/health/ready` and the frontend shell.

**Database migrations.** The migration history was squashed to a single baseline (HIS-060; the
full account is [docs/backend/Shared/migrations.md](docs/backend/Shared/migrations.md)). The
`deploy` job uploads `backend/deploy/migrate-legacy-idempotent.sql` and
`backend/deploy/adopt-baseline.sql`, starts only Postgres, runs the two with `psql` in that order,
and only then starts the API, whose boot-time `Migrate()` applies anything newer than the baseline.
On a fresh database and on a current one both scripts are no-ops, so the step costs nothing after
its first run. Deploying by hand: the same three steps, in the same order.

**Every workflow job runs on the self-hosted runner** (HIS-101). `runs-on: self-hosted` is the only
accepted value anywhere under `.github/workflows`, and
`WorkflowRunnerGuardTests.EveryJob_RunsOnTheSelfHostedRunner` fails the build if that stops being
true — including an expression that could *select* a hosted image. GitHub-hosted minutes are refused
billing on this account, so a hosted job does not run at all: it fails in seconds with a billing
annotation and tells you nothing about the commit. The former `BUILD_ON_HOSTED` variable, which
routed the image build to `ubuntu-latest`, is gone; setting it now does nothing.

What the box therefore has to provide: Docker (the deploy builds both images there, CI builds them
again as a check, and CI's backend job runs a `postgres:18` service container), plus whatever
`actions/setup-dotnet` and `actions/setup-node` need to populate the runner's tool cache on first
use. The API Dockerfile is written for a small box: the publish runs one MSBuild node with the
in-process compiler, no build servers, and every dotnet process in the build stage has its GC
hard-capped at 60 % of the container's memory (`DOTNET_GCHeapHardLimitPercent=60`). The build log
prints the publish's peak resident set (`Maximum resident set size`) — that number, against the box's
free RAM, is the headroom.

Because one box runs jobs serially, every workflow declares a `concurrency` group so a queue of
stale runs cannot block it, and any job that starts a container removes it in an `if: always()` step.

**What the deploy tells you** (HIS-102). The two migration scripts are applied unconditionally — there
is no switch that skips them, so an image can never ship against a database that has not caught up —
and the step now prints the `__EFMigrationsHistory` row count and last migration id before and after,
plus one line saying whether anything migrated. A script that trips `ON_ERROR_STOP` fails the step
with a single line naming the script and the psql error rather than a wall of output. The health
checks run as the condition of a retry loop, which `set -e` deliberately does not kill, so a transient
refusal retries instead of aborting the deploy. The job finishes by writing a summary — commit,
images with their build time and size, and the checks that ran — to the run's summary page.

The build contexts are source-only (`backend/.dockerignore`, `frontend/.dockerignore`): a checkout
that has been built locally must not send its `bin/`, `obj/`, `node_modules/` or `dist/` to the
daemon.

Operator knobs on the box (not in this repository): `docker build --memory` / `--memory-swap` cap
a single build, and `default-ulimits` in `/etc/docker/daemon.json` cap every container; the
`build` job also runs `docker builder prune -f` first so old layers do not compete for disk.
