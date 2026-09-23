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

**Where the images are built is a repository variable**, `BUILD_ON_HOSTED`:

- unset or anything but `true` — the box builds them itself. The API Dockerfile is written for a
  small box: the publish runs one MSBuild node with the in-process compiler, no build servers, and
  every dotnet process in the build stage has its GC hard-capped at 60 % of the container's memory
  (`DOTNET_GCHeapHardLimitPercent=60`). The build log prints the publish's peak resident set
  (`Maximum resident set size`) — that number, against the box's free RAM, is the headroom.
- `true` — the images are built on `ubuntu-latest`, shipped to the box as a workflow artifact and
  `docker load`ed there. The box never compiles. Set this if the self-hosted build still gets
  OOM-killed (exit 137 or 255 with no compiler error) or simply takes too long.

The build contexts are source-only (`backend/.dockerignore`, `frontend/.dockerignore`): a checkout
that has been built locally must not send its `bin/`, `obj/`, `node_modules/` or `dist/` to the
daemon.

Operator knobs on the box (not in this repository): `docker build --memory` / `--memory-swap` cap
a single build, and `default-ulimits` in `/etc/docker/daemon.json` cap every container; the
`build` job also runs `docker builder prune -f` first so old layers do not compete for disk.
