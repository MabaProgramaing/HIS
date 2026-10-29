import { ChangeDetectionStrategy, Component, computed, contentChildren, effect, inject, input, output, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { ButtonModule } from 'primeng/button';
import { TableModule, type TableLazyLoadEvent } from 'primeng/table';
import { TranslateService } from '@ngx-translate/core';
import { DataTableCellDirective } from './data-table-cell.directive';
import { DataTableExpansionDirective } from './table-expansion.directive';
import { DataTableFiltersDirective } from './table-filters.directive';
import { TableColumnFilterComponent } from './table-column-filter.component';
import { TableToolbarComponent } from './table-toolbar.component';
import { translateFallback } from './table-i18n.util';
import { loadVisibleColumnKeys, saveVisibleColumnKeys } from './table-column-visibility.util';
import type { DataTableColumn, DataTableRowAction, RecordStatusFilter, SortChange, SortDirection, TableExportRequest } from './data-table.models';

/**
 * The one table every list page in the system renders through -- a thin wrapper over PrimeNG's
 * `p-table` that standardises the chrome around it (title, search, a Filters panel, a Columns
 * visibility picker, CSV export, and the existing/deleted/all status filter) while leaving the
 * table body's per-column rendering to the host via `columns()` + the `glCell` escape-hatch
 * directive, same as before this grew the rest of the chrome.
 *
 * Two independent axes the host chooses per table, each opt-in and backward compatible:
 * - `lazy` (default true): server-paged/sorted, exactly as before -- the table never slices
 *   `items()` itself, it just reports page/sort requests via `pageChange`/`sortChange`. Set it
 *   false for a small, already-whole-array table (e.g. a reference list with no paging).
 * - `expandable` + a projected `<ng-template glExpansion let-row>`: adds a leading chevron column
 *   that opens PrimeNG's own row-expansion panel, same mechanism the few hand-rolled consumers
 *   already use (`pRowToggler` mutates the table's own expansion state; this component never reads
 *   it back, same as those).
 *
 * Owns a card around the whole thing (title/description, the toolbar row, and the table itself) so
 * they read as one widget instead of a toolbar floating above an unrelated table -- the header
 * feedback this went through twice before landing here. What it still deliberately does NOT own:
 * the page-level result-count bar, empty/loading/error states, or cursor "load more" paging --
 * `his-inventory-list-page` already centralises that one level up, and the two layers compose (a
 * page can wrap this table's card in that, unchanged).
 */
@Component({
  selector: 'gl-data-table',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonModule, NgTemplateOutlet, TableColumnFilterComponent, TableModule, TableToolbarComponent],
  template: `
    <div class="gl-data-table-card">
      <gl-table-toolbar
        [title]="title()"
        [description]="description()"
        [searchable]="searchable()"
        [search]="search()"
        (searchChange)="searchChange.emit($event)"
        [showFiltersButton]="showFiltersButton()"
        [filtersTemplate]="filtersTemplateRef()"
        [activeFilterSummary]="activeFilterSummary()"
        (clearFilters)="clearFilters.emit()"
        [showColumnPicker]="columnPicker()"
        [columns]="columns()"
        [visibleKeys]="visibleKeys()"
        (visibleKeysChange)="onVisibleKeysChange($event)"
        [exportRequest]="exportRequest()"
        [statusFilter]="statusFilterConfig() ? statusFilter() : null"
        (statusFilterChange)="statusFilterChange.emit($event)"
      >
        <!-- Forwarded one level down, so a page writes [toolbar-actions] on gl-data-table and does
             not need to know the toolbar exists.

             ngProjectAs is required, not decorative. Re-projecting through a second component
             matches the parent's select against *this* ng-content node rather than against the
             button that lands in it, and an ng-content carries no attributes -- so without it the
             toolbar's own select matches nothing and the button silently disappears from the page
             entirely. -->
        <ng-content select="[toolbar-actions]" ngProjectAs="[toolbar-actions]" />
      </gl-table-toolbar>

      <p-table
        [value]="tableValue()"
        [lazy]="lazy()"
        [paginator]="lazy() && !virtualScroll() && totalCount() > pageSize()"
        [rows]="pageSize()"
        [first]="pageIndex() * pageSize()"
        [totalRecords]="totalCount()"
        [loading]="loading()"
        [customSort]="true"
        [sortField]="sortKey()"
        [sortOrder]="sortDirection() === 'desc' ? -1 : 1"
        [rowHover]="clickableRows()"
        [tableStyleClass]="clickableRows() ? 'gl-data-table--clickable' : ''"
        [dataKey]="rowKey()"
        [scrollable]="scrollable() || virtualScroll()"
        [scrollHeight]="effectiveScrollHeight()"
        [virtualScroll]="virtualScroll()"
        [virtualScrollItemSize]="virtualScrollItemSize()"
        [expandedRowKeys]="expandedRowKeys()"
        [selectionMode]="selectable() ? 'multiple' : null"
        [selection]="selection()"
        (selectionChange)="selectionChange.emit($event)"
        (onLazyLoad)="onLazyLoad($event)"
        (onRowExpand)="rowExpand.emit($event.data)"
        (onRowCollapse)="rowCollapse.emit($event.data)"
      >
        <ng-template #header>
          <tr>
            @if (selectable()) {
              <th style="width: 2.5rem"><p-table-header-checkbox /></th>
            }
            @if (expandable()) {
              <th style="width: 2.5rem"></th>
            }
            @for (column of visibleColumns(); track column.key) {
              <th [pSortableColumn]="column.sortable ? column.key : undefined">
                <span class="gl-data-table__header-cell">
                  <span class="gl-data-table__header-text">
                    {{ column.header }}
                    @if (column.sortable) {
                      <p-sort-icon [field]="column.key" />
                    }
                  </span>
                  @if (column.filterable) {
                    <gl-table-column-filter
                      [value]="columnFilters()[column.key] || ''"
                      (valueChange)="onColumnFilterChange(column.key, $event)"
                    />
                  }
                </span>
              </th>
            }
            @if (showActionsColumn()) {
              <th class="gl-data-table__actions-cell">{{ actionsHeader() }}</th>
            }
          </tr>
        </ng-template>
        <ng-template #body let-row let-expanded="expanded">
          <tr [class]="rowClassFor(row)" (click)="rowClick.emit(row)">
            @if (selectable()) {
              <td (click)="$event.stopPropagation()"><p-table-checkbox [value]="row" [disabled]="isSelectionDisabled(row)" /></td>
            }
            @if (expandable()) {
              <td>
                <p-button
                  type="button"
                  [pRowToggler]="row"
                  [text]="true"
                  [rounded]="true"
                  size="small"
                  [icon]="expanded ? 'pi pi-chevron-down' : 'pi pi-chevron-right'"
                />
              </td>
            }
            @for (column of visibleColumns(); track column.key) {
              <td>
                @if (cellTemplateFor(column); as tpl) {
                  <ng-container [ngTemplateOutlet]="tpl" [ngTemplateOutletContext]="{ $implicit: row, row: row }" />
                } @else if (column.tone) {
                  <span class="gl-data-table__badge" [class]="'gl-data-table__badge--' + column.tone(row)">{{ cellValue(row, column) }}</span>
                } @else {
                  {{ cellValue(row, column) }}
                }
              </td>
            }
            @if (showActionsColumn()) {
              <td class="gl-data-table__actions-cell">
                <span class="gl-data-table__actions-group">
                  @if (editable()) {
                    <p-button
                      type="button"
                      [text]="true"
                      size="small"
                      severity="secondary"
                      icon="pi pi-pencil"
                      [disabled]="isEditDisabled(row)"
                      [attr.aria-label]="editLabel()"
                      [title]="editLabel()"
                      (onClick)="handleEdit($event, row)"
                    />
                  }
                  @if (deletable()) {
                    <p-button
                      type="button"
                      [text]="true"
                      size="small"
                      severity="danger"
                      icon="pi pi-trash"
                      [disabled]="isDeleteDisabled(row)"
                      [attr.aria-label]="deleteLabel()"
                      [title]="deleteLabel()"
                      (onClick)="handleDelete($event, row)"
                    />
                  }
                  @for (action of rowActions(); track action.icon) {
                    @if (isRowActionVisible(action, row)) {
                      <p-button
                        type="button"
                        [text]="true"
                        size="small"
                        [severity]="action.severity ?? 'secondary'"
                        [icon]="action.icon"
                        [loading]="isRowActionLoading(action, row)"
                        [disabled]="isRowActionDisabled(action, row)"
                        [attr.aria-label]="action.label"
                        [title]="action.label"
                        (onClick)="handleRowAction($event, action, row)"
                      />
                    }
                  }
                </span>
              </td>
            }
          </tr>
        </ng-template>
        @if (expandable()) {
          <ng-template #expandedrow let-row>
            <tr>
              <td [attr.colspan]="visibleColumns().length + 1 + (selectable() ? 1 : 0) + (showActionsColumn() ? 1 : 0)">
                @if (expansionTemplateRef(); as tpl) {
                  <ng-container [ngTemplateOutlet]="tpl" [ngTemplateOutletContext]="{ $implicit: row, row: row }" />
                }
              </td>
            </tr>
          </ng-template>
        }
        <ng-template #emptymessage>
          <tr>
            <td
              [attr.colspan]="visibleColumns().length + (selectable() ? 1 : 0) + (expandable() ? 1 : 0) + (showActionsColumn() ? 1 : 0)"
              class="gl-data-table__empty"
            >
              {{ emptyMessage() }}
            </td>
          </tr>
        </ng-template>
        @if (showTotalsRow()) {
          <ng-template #footer>
            <tr class="gl-data-table__totals-row">
              @if (selectable()) {
                <td></td>
              }
              @if (expandable()) {
                <td></td>
              }
              @for (column of visibleColumns(); track column.key; let i = $index) {
                <td>{{ i === 0 ? resolvedTotalsLabel() : (totals()?.[column.key] ?? '') }}</td>
              }
              @if (showActionsColumn()) {
                <td class="gl-data-table__actions-cell"></td>
              }
            </tr>
          </ng-template>
        }
      </p-table>
    </div>
  `,
  styleUrl: './data-table.component.scss',
})
export class DataTableComponent<T> {
  readonly items = input<readonly T[]>([]);
  readonly columns = input<readonly DataTableColumn<T>[]>([]);
  readonly totalCount = input(0);
  readonly pageSize = input(20);
  readonly pageIndex = input(0);
  readonly sortKey = input<string | null>(null);
  readonly sortDirection = input<SortDirection | null>(null);
  readonly loading = input(false);
  readonly clickableRows = input(false);
  readonly rowKey = input('id');

  /** Server-paged/sorted (the original behaviour) when true; a plain, already-whole array when false. */
  readonly lazy = input(true);

  readonly scrollable = input(false);
  readonly scrollHeight = input<string | undefined>(undefined);

  /**
   * Client-side row virtualisation for a large `items()` array -- only the rows in view are ever in
   * the DOM. Proven for a `lazy=false` table holding a big already-fetched list (e.g. a large
   * reference catalogue); for a `lazy=true` table it passes the flags through to PrimeNG as-is, but
   * this component still replaces the full page on every `onLazyLoad` (see `onLazyLoad` below) rather
   * than accumulating chunks, so it does not yet give true infinite server-side scroll.
   */
  readonly virtualScroll = input(false);
  readonly virtualScrollItemSize = input(46);

  protected readonly effectiveScrollHeight = computed(() => this.scrollHeight() ?? (this.virtualScroll() ? '480px' : undefined));

  readonly expandable = input(false);
  /** Fires when a row's expansion panel opens/closes -- e.g. to lazy-load that row's detail on first open. */
  readonly rowExpand = output<T>();
  readonly rowCollapse = output<T>();

  /**
   * Adds a checkbox column (plus a header "select all") for multi-row selection -- e.g. picking
   * several rows to drive one batch action. The host owns the selection state; this component only
   * renders PrimeNG's own checkbox column against it and reports changes back.
   */
  readonly selectable = input(false);
  readonly selection = input<readonly T[]>([]);
  readonly selectionChange = output<T[]>();

  /** Disables one row's checkbox (e.g. it is already committed elsewhere) without removing it from the list. Default: never disabled. */
  readonly selectionDisabled = input<((row: T) => boolean) | null>(null);

  /** Extra CSS class(es) for a row's `<tr>`, computed per row -- e.g. to highlight an overdue or critical row. Return '' for no extra class. */
  readonly rowClass = input<((row: T) => string) | null>(null);

  /**
   * A totals/summary row rendered in the table's footer. Keyed by `DataTableColumn.key`; the host
   * computes the values (typically from a backend summary covering the whole filtered set, not just
   * the current page) and formats them as display strings. The first visible column always shows
   * `totalsLabel` instead of a value. Omit (leave null) for no totals row at all.
   */
  readonly totals = input<Readonly<Record<string, string>> | null>(null);
  readonly totalsLabel = input<string | null>(null);

  protected readonly showTotalsRow = computed(() => this.totals() !== null);

  /** A unique, stable id for this table (e.g. `'admin-roles-list'`) -- enables persisting the Columns picker's choice. Omit to keep it session-only. */
  readonly tableId = input<string | null>(null);

  readonly title = input<string | null>(null);
  /** A one-line subtitle under the title explaining what this table is for. */
  readonly description = input<string | null>(null);

  readonly searchable = input(false);
  readonly search = input('');
  readonly searchChange = output<string>();

  readonly showFiltersButton = input(false);
  readonly activeFilterSummary = input<readonly string[]>([]);
  readonly clearFilters = output<void>();

  /** Per-column filter values, keyed by `DataTableColumn.key` -- only columns with `filterable: true` show the icon. */
  readonly columnFilters = input<Readonly<Record<string, string>>>({});
  readonly columnFiltersChange = output<Record<string, string>>();

  readonly columnPicker = input(false);

  readonly exportRequest = input<TableExportRequest | null>(null);

  /** Whether this table offers the Existing/Deleted/All control at all -- most tables don't. */
  readonly statusFilterConfig = input(false);
  readonly statusFilter = input<RecordStatusFilter>('ActiveOnly');
  readonly statusFilterChange = output<RecordStatusFilter>();

  readonly pageChange = output<number>();
  readonly sortChange = output<SortChange>();
  readonly rowClick = output<T>();

  /** Adds a built-in Edit button to the Actions column. */
  readonly editable = input(false);
  readonly editDisabled = input<((row: T) => boolean) | null>(null);
  readonly edit = output<T>();

  /** Adds a built-in Delete button to the Actions column. */
  readonly deletable = input(false);
  readonly deleteDisabled = input<((row: T) => boolean) | null>(null);
  readonly delete = output<T>();

  /** Extra, page-specific buttons shown alongside Edit/Delete -- e.g. "Deactivate" or "Resend invite". */
  readonly rowActions = input<readonly DataTableRowAction<T>[]>([]);

  private readonly cellTemplates = contentChildren(DataTableCellDirective);
  private readonly expansionTemplates = contentChildren(DataTableExpansionDirective);
  private readonly filterTemplates = contentChildren(DataTableFiltersDirective);

  private readonly translate = inject(TranslateService);

  protected readonly expandedRowKeys = signal<Record<string, boolean>>({});

  protected readonly visibleKeys = signal<ReadonlySet<string>>(new Set());

  /**
   * False until the one-time derivation below has run. `visibleColumns` falls back to the plain
   * default set while this is false, rather than to `visibleKeys` (still empty at that point) --
   * otherwise the table would render with zero columns for the first tick after the real columns
   * arrive (signal `input()` values aren't available at construction time, so this can't be seeded
   * synchronously in the constructor).
   */
  private readonly columnsReady = signal(false);

  constructor() {
    effect(() => {
      const columns = this.columns();

      if (this.columnsReady() || columns.length === 0) {
        return;
      }

      this.visibleKeys.set(this.deriveInitialVisibleKeys(columns));
      this.columnsReady.set(true);
    });
  }

  protected readonly visibleColumns = computed(() => {
    const columns = this.columns();

    return this.columnsReady()
      ? columns.filter((column) => this.visibleKeys().has(column.key))
      : columns.filter((column) => column.alwaysVisible || column.defaultVisible !== false);
  });

  protected readonly expansionTemplateRef = computed(() => this.expansionTemplates()[0]?.templateRef ?? null);

  protected readonly filtersTemplateRef = computed(() => this.filterTemplates()[0]?.templateRef ?? null);

  protected readonly showActionsColumn = computed(() => this.editable() || this.deletable() || this.rowActions().length > 0);

  protected readonly actionsHeader = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.actions', 'Actions');
  });

  protected readonly editLabel = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.edit', 'Edit');
  });

  protected readonly deleteLabel = computed(() => {
    this.translate.currentLang();
    return translateFallback(this.translate, 'common.delete', 'Delete');
  });

  protected readonly resolvedTotalsLabel = computed(() => {
    this.translate.currentLang();
    return this.totalsLabel() ?? translateFallback(this.translate, 'common.total', 'Total');
  });

  // Falls back to the previous hardcoded string when the host app's own i18n catalog
  // doesn't define the key yet (this component is shared across every module app) --
  // apps that haven't added "common.noRecordsFound" see exactly the old text, not a raw key.
  protected readonly emptyMessage = computed(() => {
    this.translate.currentLang();
    const translated = this.translate.instant('common.noRecordsFound');
    return translated === 'common.noRecordsFound' ? 'No records found.' : translated;
  });

  protected tableValue(): T[] {
    return this.items() as T[];
  }

  protected cellTemplateFor(column: DataTableColumn<T>) {
    return this.cellTemplates().find((template) => template.glCell() === column.key)?.templateRef;
  }

  protected cellValue(row: T, column: DataTableColumn<T>): string {
    if (column.cell) {
      return column.cell(row);
    }

    const value = (row as Record<string, unknown>)[column.key];
    return value === null || value === undefined ? '' : String(value);
  }

  protected isEditDisabled(row: T): boolean {
    const predicate = this.editDisabled();
    return predicate ? predicate(row) : false;
  }

  protected isDeleteDisabled(row: T): boolean {
    const predicate = this.deleteDisabled();
    return predicate ? predicate(row) : false;
  }

  protected isSelectionDisabled(row: T): boolean {
    const predicate = this.selectionDisabled();
    return predicate ? predicate(row) : false;
  }

  protected isRowActionVisible(action: DataTableRowAction<T>, row: T): boolean {
    return action.visible ? action.visible(row) : true;
  }

  protected isRowActionDisabled(action: DataTableRowAction<T>, row: T): boolean {
    return action.disabled ? action.disabled(row) : false;
  }

  protected isRowActionLoading(action: DataTableRowAction<T>, row: T): boolean {
    return action.loading ? action.loading(row) : false;
  }

  protected rowClassFor(row: T): string {
    const fn = this.rowClass();
    return fn ? fn(row) : '';
  }

  // Action buttons sit inside a row whose <tr> also emits rowClick -- stopping propagation here
  // keeps clicking "Delete" from also navigating via the row's own click handler.
  protected handleEdit(event: Event, row: T): void {
    event.stopPropagation();
    this.edit.emit(row);
  }

  protected handleDelete(event: Event, row: T): void {
    event.stopPropagation();
    this.delete.emit(row);
  }

  protected handleRowAction(event: Event, action: DataTableRowAction<T>, row: T): void {
    event.stopPropagation();
    action.onClick(row);
  }

  protected onLazyLoad(event: TableLazyLoadEvent): void {
    if (!this.lazy()) {
      return;
    }

    const first = event.first ?? 0;
    const newPageIndex = Math.floor(first / this.pageSize());

    if (newPageIndex !== this.pageIndex()) {
      this.pageChange.emit(newPageIndex);
    }

    const sortField = Array.isArray(event.sortField) ? event.sortField[0] : event.sortField;

    if (sortField) {
      const direction: SortDirection = event.sortOrder === -1 ? 'desc' : 'asc';

      if (sortField !== this.sortKey() || direction !== this.sortDirection()) {
        this.sortChange.emit({ key: sortField, direction });
      }
    }
  }

  protected onColumnFilterChange(key: string, value: string): void {
    const next = { ...this.columnFilters() };

    if (value) {
      next[key] = value;
    } else {
      delete next[key];
    }

    this.columnFiltersChange.emit(next);
  }

  protected onVisibleKeysChange(keys: ReadonlySet<string>): void {
    this.visibleKeys.set(keys);

    const tableId = this.tableId();

    if (tableId) {
      saveVisibleColumnKeys(tableId, keys);
    }
  }

  private deriveInitialVisibleKeys(columns: readonly DataTableColumn<T>[]): ReadonlySet<string> {
    const tableId = this.tableId();
    const persisted = tableId ? loadVisibleColumnKeys(tableId) : null;

    if (persisted) {
      const keys = new Set(persisted.filter((key) => columns.some((column) => column.key === key)));

      for (const column of columns) {
        if (column.alwaysVisible) {
          keys.add(column.key);
        }
      }

      return keys;
    }

    return new Set(columns.filter((column) => column.alwaysVisible || column.defaultVisible !== false).map((column) => column.key));
  }
}
