import { ChangeDetectionStrategy, Component, computed, contentChildren, inject, input, output } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { TableModule, type TableLazyLoadEvent } from 'primeng/table';
import { TranslateService } from '@ngx-translate/core';
import { DataTableCellDirective } from './data-table-cell.directive';
import type { DataTableColumn, SortChange, SortDirection } from './data-table.models';

/**
 * Server-side paged/sorted table -- it never slices `items` itself, it just tells the caller
 * (via pageChange/sortChange) what page and sort order was requested, matching the backend's
 * offset-pagination + keyset-pagination split. Thin wrapper over PrimeNG's p-table in lazy mode;
 * onLazyLoad fires on init and on every page/sort change combined, so pageChange/sortChange only
 * re-emit when the corresponding value actually changed, to match the old, more granular API.
 */
@Component({
  selector: 'gl-data-table',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TableModule, NgTemplateOutlet],
  template: `
    <p-table
      [value]="tableValue()"
      [lazy]="true"
      [paginator]="totalCount() > pageSize()"
      [rows]="pageSize()"
      [first]="pageIndex() * pageSize()"
      [totalRecords]="totalCount()"
      [loading]="loading()"
      [customSort]="true"
      [sortField]="sortKey()"
      [sortOrder]="sortDirection() === 'desc' ? -1 : 1"
      [rowHover]="clickableRows()"
      [tableStyleClass]="clickableRows() ? 'gl-data-table--clickable' : ''"
      (onLazyLoad)="onLazyLoad($event)"
    >
      <ng-template #header>
        <tr>
          @for (column of columns(); track column.key) {
            <th [pSortableColumn]="column.sortable ? column.key : undefined">
              {{ column.header }}
              @if (column.sortable) {
                <p-sort-icon [field]="column.key" />
              }
            </th>
          }
        </tr>
      </ng-template>
      <ng-template #body let-row>
        <tr (click)="rowClick.emit(row)">
          @for (column of columns(); track column.key) {
            <td>
              @if (cellTemplateFor(column); as tpl) {
                <ng-container [ngTemplateOutlet]="tpl" [ngTemplateOutletContext]="{ $implicit: row, row: row }" />
              } @else {
                {{ cellValue(row, column) }}
              }
            </td>
          }
        </tr>
      </ng-template>
      <ng-template #emptymessage>
        <tr>
          <td [attr.colspan]="columns().length" class="gl-data-table__empty">{{ emptyMessage() }}</td>
        </tr>
      </ng-template>
    </p-table>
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

  readonly pageChange = output<number>();
  readonly sortChange = output<SortChange>();
  readonly rowClick = output<T>();

  private readonly cellTemplates = contentChildren(DataTableCellDirective);
  private readonly translate = inject(TranslateService);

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

  protected onLazyLoad(event: TableLazyLoadEvent): void {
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
}
