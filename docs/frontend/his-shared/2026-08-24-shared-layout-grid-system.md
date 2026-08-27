# Shared layout grid system (2026-08-24)

## What and why

71 page SCSS files across the modules had grown by copy-paste: the same page column, header row,
sidebar+content grid, form rows, card chrome, table-cell helpers, and empty states restated in
every file (the empty state alone existed 23 times, the two-column sidebar grid 12 times with
three accidental variations). Instead of adopting a utility-class framework (PrimeFlex is
deprecated by PrimeTek; a Tailwind retrofit would be a codebase-wide rewrite), the repeated
shapes were extracted into SCSS mixins next to the existing `forms.scss`:

**`his-shared/src/lib/ui/styles/layout.scss`** — `page`, `page-header`, `sidebar-grid`,
`form-row`, `form-stack`, `form-actions`, `filters-row`, `card-header`, `card-title`,
`toggle-label`, `code-cell`, `actions-col`, `clickable-row`, `loading-cell`, `pager`,
`empty-state` (+icon/title/subtitle), `empty-note`.

Pages keep their BEM class names and `@include` the shape. A scripted pass replaced 203
exact-duplicate rule blocks across 46 files; blocks that genuinely differ were left alone.
Convention documented in `frontend/README.md` (UI conventions).

## Known follow-up

The HR module (merged from the Arikat branch) still uses raw `<table>`/`<select>`/`<button>`
markup in ~68 components — it predates the PrimeNG-everywhere conversion. Its table/select
styles stay in the page files on purpose: they get deleted when those screens move to
p-table/p-select, same as the inventory module did.
