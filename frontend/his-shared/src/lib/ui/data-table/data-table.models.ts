import type { StatusBadgeTone } from '../status-badge.util';

export interface DataTableColumn<T> {
  key: string;
  header: string;
  sortable?: boolean;
  cell?: (row: T) => string;
  /** Renders the cell as a colored status pill in this tone instead of plain text -- e.g. `(row) => statusBadgeTone(row.status)`. */
  tone?: (row: T) => StatusBadgeTone;
  /** Column stays out of the Columns picker and can never be hidden (e.g. an identity column). Default false. */
  alwaysVisible?: boolean;
  /** Whether the column starts visible, before any saved preference is applied. Default true. */
  defaultVisible?: boolean;
  /** Included in a CSV export's header row. Default true -- set false for a column that only makes sense on screen (e.g. a row-actions column). */
  exportable?: boolean;
  /** Shows a per-column filter icon in the header. The table only tracks the typed value (`columnFilters`/`columnFiltersChange`) -- the host decides what it means against its own backend. */
  filterable?: boolean;
}

export type SortDirection = 'asc' | 'desc';

export interface SortChange {
  key: string;
  direction: SortDirection;
}

/**
 * Mirrors the backend `DeletedFilter` enum member names exactly (see
 * `GreenLand.Application.Common.Models.DeletedFilter`) -- it's sent straight through as the
 * `deletedFilter` query parameter, so keep the two in sync if either side adds a value.
 */
export type RecordStatusFilter = 'ActiveOnly' | 'DeletedOnly' | 'All';

/** What a table hands its Export button so it can ask the server for the same filtered list, whole. */
export interface TableExportRequest {
  /** The list's own API path, e.g. `/roles`. */
  path: string;
  /** The filters currently applied -- the same ones the table's own load request sends. */
  params: Record<string, string | number | boolean | readonly string[] | undefined>;
  /** File name stem; the server adds the timestamp. */
  name: string;
}

/** An extra, page-specific button in the Actions column, alongside the built-in Edit/Delete. */
export interface DataTableRowAction<T> {
  icon: string;
  label: string;
  onClick: (row: T) => void;
  severity?: 'danger' | 'secondary' | 'success' | 'info' | 'warn';
  /** Hidden for a row when this returns false. Default: always shown. */
  visible?: (row: T) => boolean;
  /** Disabled for a row when this returns true. Default: never disabled. */
  disabled?: (row: T) => boolean;
  /** Shows a spinner in place of the icon for a row while this returns true. Default: never loading. */
  loading?: (row: T) => boolean;
}
