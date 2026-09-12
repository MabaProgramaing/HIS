# GreenLand HIS

[![CI](https://github.com/MabaProgramaing/HIS/actions/workflows/ci.yml/badge.svg?branch=inventory)](https://github.com/MabaProgramaing/HIS/actions/workflows/ci.yml)

Hospital information system: `backend/` (.NET 10, EF Core, PostgreSQL) and `frontend/` (Angular 22
Nx workspace — `his-shared` plus one application per module).

- Development rules every contributor follows: [CLAUDE.md](CLAUDE.md).
- What changed, per task: [CHANGELOG.md](CHANGELOG.md).
- Inventory module notes: [docs/backend/Inventory/](docs/backend/Inventory/) and
  [docs/frontend/his-inventory/](docs/frontend/his-inventory/).

Every push runs `.github/workflows/ci.yml`: a Release build with the Domain, API and inventory
Application tests against a PostgreSQL service, and lint / unit tests / production build for
`his-shared` and `his-inventory`. Run it manually with "full tests" to cover every module's
Application tests.
