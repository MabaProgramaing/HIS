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
