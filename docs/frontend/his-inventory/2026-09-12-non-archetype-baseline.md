# Inventory styling baseline — 2026-09-12

Re-baseline of the 2026-09-03 report's "26 non-archetype pages" (§6 item 5). That figure predates
HIS-002 (item-form onto the form template), HIS-003 (six list pages onto the shared primitives) and
the five dialog batches (HIS-007/009/011/012/015), and no longer describes the code.

## Method

Every `*.scss` under `frontend/his-inventory/src/app` was scanned for declarations that state a
colour, radius, shadow or spacing value literally instead of through a `--gl-*` token or a
`layout.scss` / `inventory-page.scss` mixin:

```
grep -rnE "#[0-9a-fA-F]{3,8}\b|rgba?\(|hsla?\(|border-radius:\s*[0-9.]+(px|rem|em)|box-shadow:\s*[^v;]|^\s*(padding|margin|gap|padding-[a-z]+|margin-[a-z]+):\s*[0-9.]+(px|rem|em)" --include=*.scss .
```

`0` values are not counted (`margin: 0` is not a magic number). Font sizes, opacities and widths
are outside the four categories the roadmap names and were not counted, but two related findings are
listed under **Other** because they are the same mistake in a different property.

## Result before HIS-018

**14 page stylesheets carried 21 literal values in total — not 26 pages.** Every one of them already
sits on `page.card` / `layout.*` for its structure; what remained was hand-typed spacing inside an
otherwise tokenised file, plus one colour.

| # | Stylesheet | Colour | Radius | Shadow | Spacing | Literal lines |
|---|---|---|---|---|---|---|
| 1 | `suppliers/supplier-scorecard.page.scss` | – | – | – | 3 | `padding: 0.75rem 1.25rem`, `margin-bottom: 0.5rem`, `margin: 0.5rem 0 0` (+ `var(--gl-radius-md, 0.5rem)` — the token does not exist, so the fallback literal was what rendered) |
| 2 | `rfid/rfid.page.scss` | – | – | – | 3 | `padding: 1rem`, `margin: 0.15rem 0 0`, `margin-top: 0.15rem` |
| 3 | `barcodes/barcode.page.scss` | – | – | – | 2 | `padding: 1rem`, `margin: 0.15rem 0 0` |
| 4 | `procedures/procedure-template.page.scss` | – | – | – | 2 | `margin: 0.5rem 0`, `padding: 0.75rem 1rem` (+ `margin-block-end: 1rem`) |
| 5 | `procedures/procedure-template-detail.page.scss` | – | – | – | 2 | `margin: 0.5rem 0`, `padding: 0.75rem 1rem` (+ `margin-block-end: 1rem`) |
| 6 | `analytics/kpi.page.scss` | – | – | – | 1 | `padding: 1rem` |
| 7 | `audit-log/audit-log.page.scss` | – | – | – | 1 | `padding: 0.1875rem 0.625rem` |
| 8 | `ledger/ledger.page.scss` | 1 | – | – | – | `color: #fff` |
| 9 | `distribution/requisition-detail.page.scss` | – | – | – | 1 | `padding-block: 0.375rem` |
| 10 | `distribution/requisition-list.page.scss` | – | – | – | 1 | `padding-block: 0.375rem` |
| 11 | `distribution/transfer-detail.page.scss` | – | – | – | 1 | `padding-block: 0.375rem` |
| 12 | `distribution/transfer-list.page.scss` | – | – | – | 1 | `padding-block: 0.375rem` |
| 13 | `warehouse-shortages/warehouse-shortages.page.scss` | – | – | – | 1 | `margin: 0.25rem 0` |
| 14 | `shared/inventory-list-page.component.scss` | – | – | – | 1 | `padding: 0.125rem 0.5rem` |

`shared/inventory-page.scss` matched the shadow pattern on `box-shadow: var(--gl-shadow-card)` —
a token, not a literal — and is not in the list.

### Other (same mistake, different property)

- Tokens referenced that **do not exist** in `his-shared/src/lib/ui/styles/tokens.scss`, so the
  declaration silently falls back to the browser default or an inline literal:
  `--gl-color-surface-alt` (supplier-scorecard — fixed in HIS-018), `--gl-font-family-mono`
  (audit-log; his-shared has no monospace token — a genuine gap), `--gl-font-weight-regular`
  (dashboard; the token is `--gl-font-weight-normal`), `--gl-line-height-relaxed`
  (recall-detail; the scale ends at `--gl-line-height-base`).
- Literal fallbacks on real tokens (`var(--gl-font-size-xs, 0.75rem)` in inventory-page,
  purchase-order-form, ledger, dashboard; `var(--gl-font-size-2xl, 1.5rem)` in
  integration-diagnostics) — harmless while the token exists, but they let a stale value hide.

## HIS-018 migrated rows 1–8

Values moved onto the `--gl-space-*` scale (0.15rem → `--gl-space-1`, 0.1875/0.625rem →
`--gl-space-1`/`--gl-space-3` — chip padding lands on the scale rather than beside it), `#fff` →
`--gl-color-text-on-primary`, and the phantom `--gl-radius-md` → `--gl-radius`. BEM names unchanged;
every card was already on `page.card`.

## HIS-020 migrated rows 9–14 — list closed

The four distribution pages' movement line (`padding-block: 0.375rem` → `--gl-space-2`),
warehouse-shortages' supplier score (`margin: 0.25rem 0` → `--gl-space-1 0`) and the list frame's
filter chip (`padding: 0.125rem 0.5rem` → `--gl-space-1 --gl-space-2`). The baseline grep across
`his-inventory` now returns only `shared/inventory-page.scss:77 box-shadow: var(--gl-shadow-card)`,
which is a token. **0 literals remain; report §6 item 5 is done.**

## Still open (the *Other* list only)

The phantom tokens and literal fallbacks under **Other** are outside the four counted categories.
The one genuine his-shared gap is a monospace font-family token.
