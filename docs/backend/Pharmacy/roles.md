# Pharmacy role model (HIS-058)

Four baseline roles, seeded by `IdentitySeeder` on every boot (idempotent: an existing role keeps
its name and gains any permission the seed adds; custom roles are never touched). The cut follows
the implementation plan's separation of duties — **nobody checks their own work**:

| | Pharmacy Technician | Pharmacist | Pharmacy Manager | Infection Control |
|---|:-:|:-:|:-:|:-:|
| `module:pharmacy` | ✓ | ✓ | ✓ | ✓ |
| `pharmacy:reference-data:read` | ✓ | ✓ | ✓ | ✓ |
| `pharmacy:locations:read` / `:write` | ✓ / – | ✓ / – | ✓ / ✓ | – |
| `pharmacy:medications:read` / `:write` | ✓ / – | ✓ / – | ✓ / ✓ | ✓ / – |
| `pharmacy:products:read` / `:write` | ✓ / – | ✓ / – | ✓ / ✓ | – |
| `pharmacy:formulary:read` / `:govern` | – | ✓ / – | ✓ / ✓ | – |
| `pharmacy:alternatives:read` / `:write` | – | ✓ / – | ✓ / ✓ | – |
| `pharmacy:orders:read` / `:manage` | ✓ / – | ✓ / ✓ | ✓ / – | ✓ / – |
| `pharmacy:orders:progress` (board moves, HIS-062) | ✓ | ✓ | – | – |
| `pharmacy:orders:cross-facility:read` (board across sites, HIS-062) | – | – | ✓ | – |
| `pharmacy:verification:read` / `:perform` | – | ✓ / ✓ | ✓ / – | ✓ / – |
| `pharmacy:dispensing:read` | ✓ | ✓ | ✓ | – |
| `pharmacy:dispensing:dispense` (finalize) | – | ✓ | – | – |
| `pharmacy:dispensing:deliver` | ✓ | ✓ | – | – |
| `pharmacy:dispense:label` | ✓ | ✓ | – | – |
| `pharmacy:returns:read` / `:record` | ✓ / – | ✓ / ✓ | ✓ / – | – |
| `pharmacy:interventions:read` / `:record` | – | ✓ / ✓ | ✓ / – | – |
| `pharmacy:controlled:read` | ✓ | ✓ | ✓ | – |
| `pharmacy:controlled:reconcile` (count) | ✓ | ✓ | – | – |
| `pharmacy:controlled:investigate` | – | – | ✓ | – |
| `pharmacy:compounding:read` | ✓ | ✓ | ✓ | – |
| `pharmacy:compounding:prepare` | ✓ | – | – | – |
| `pharmacy:compounding:release` (final check) | – | ✓ | – | – |
| `pharmacy:compounding:author` / `:publish` | – | – | ✓ / ✓ | – |
| `pharmacy:shortages:read` / `:manage` | ✓ / – | ✓ / – | ✓ / ✓ | ✓ / – |
| `pharmacy:recalls:read` / `:manage` | ✓ / – | ✓ / – | ✓ / ✓ | ✓ / – |
| `pharmacy:analytics:read` | – | ✓ | ✓ | ✓ |
| `pharmacy:alerts:read` | – | ✓ | ✓ | ✓ |
| `module:inventory`, `inventory:dashboard:read`, `inventory:alert-rules:read` / `:manage` | – | – | ✓ | – |

## Deliberately on no role

Granted per person, audited, never bundled into a job title
(`IdentitySeeder.IntentionallyUnassignedPharmacyPermissions`):

- `pharmacy:verify:override-stale-parameters` — verify although a required patient parameter is
  stale (HIS-055): a documented clinical override per verification.
- `pharmacy:dispense:reverse` — reverse a finalized dispense as a correction (HIS-056): undoes stock,
  charge and register in one act; a named senior pharmacist gets it.

## The rules the tests hold

`tests/GreenLand.Application.Tests/Features/Pharmacy/PharmacyRoleModelTests.cs`:

- every `pharmacy:*` code is on at least one baseline role or in the intentionally-unassigned list,
  and that list names only real, ungranted codes;
- no role holds both halves of a segregation pair: `compounding:prepare` / `compounding:release`,
  `controlled:reconcile` / `controlled:investigate`, `compounding:author` / `compounding:release`;
- only the Pharmacist verifies and finalizes; the Technician does neither and cannot release a
  preparation; the Manager governs but does not verify or dispense; Infection Control holds reads
  only;
- a pharmacy role carries nothing outside the module except the listed allowance (the shared alert
  rules page, which lives under inventory);
- seeding twice changes nothing and leaves a site-defined role and its permissions alone.

The Pharmacy Manager's inventory codes exist because the alert rules (HIS-041/057) are managed on
the inventory settings page; a module-neutral home for that page is on the follow-up list.

## GTIN input (also HIS-058)

`SaveMedicationProductCommand.GlobalTradeItemNumber` is refused unless it is 8, 12, 13 or 14
digits with a valid GS1 check digit (`Gs1CheckDigit.NormaliseGtin`). Before this an invalid GTIN
was stored and the dispense label (HIS-053) silently dropped AI (01) for it. An empty value is
still allowed — not every product carries a GTIN.
