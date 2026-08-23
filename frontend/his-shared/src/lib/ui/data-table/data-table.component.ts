import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { SkeletonComponent } from '../skeleton/skeleton.component';
import type { DataTableColumn, SortChange, SortDirection } from './data-table.models';

/**
 * Server-side paged/sorted table -- it never slices `items` itself, it just tells the caller
 * (via pageChange/sortChange) what page and sort order was requested, matching the backend's
 * offset-pagination + keyset-pagination split.
 */
@Component({
  selector: 'gl-data-table',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SkeletonComponent],
  template: `
    <table class="gl-data-table">
      <thead>
        <tr>
          @for (column of columns(); track column.key) {
            <th
              [class.gl-data-table__sortable]="column.sortable"
              (click)="column.sortable && onSort(column.key)"
            >
              {{ column.header }}
              @if (column.sortable && sortKey() === column.key) {
                <span class="gl-data-table__sort-icon">{{ sortDirection() === 'asc' ? '▲' : '▼' }}</span>
              }
            </th>
          }
        </tr>
      </thead>
      <tbody>
        @if (loading()) {
          @for (row of skeletonRows; track $index) {
            <tr>
              @for (column of columns(); track column.key) {
                <td><gl-skeleton /></td>
              }
            </tr>
          }
        } @else if (items().length === 0) {
          <tr>
            <td [attr.colspan]="columns().length" class="gl-data-table__empty">No records found.</td>
          </tr>
        } @else {
          @for (row of items(); track $index) {
            <tr [class.gl-data-table__row--clickable]="clickableRows()" (click)="rowClick.emit(row)">
              @for (column of columns(); track column.key) {
                <td>{{ cellValue(row, column) }}</td>
              }
            </tr>
          }
        }
      </tbody>
    </table>

    @if (totalCount() > pageSize()) {
      <div class="gl-data-table__pager">
        <span>{{ rangeLabel() }}</span>
        <div class="gl-data-table__pager-buttons">
          <button type="button" [disabled]="pageIndex() === 0" (click)="pageChange.emit(pageIndex() - 1)">Prev</button>
          <button type="button" [disabled]="!hasNextPage()" (click)="pageChange.emit(pageIndex() + 1)">Next</button>
        </div>
      </div>
    }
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

  protected readonly skeletonRows = Array.from({ length: 5 });

  protected readonly hasNextPage = computed(() => (this.pageIndex() + 1) * this.pageSize() < this.totalCount());

  protected readonly rangeLabel = computed(() => {
    const start = this.pageIndex() * this.pageSize() + 1;
    const end = Math.min(start + this.pageSize() - 1, this.totalCount());
    return `${start}-${end} of ${this.totalCount()}`;
  });

  protected cellValue(row: T, column: DataTableColumn<T>): string {
    if (column.cell) {
      return column.cell(row);
    }

    const value = (row as Record<string, unknown>)[column.key];
    return value === null || value === undefined ? '' : String(value);
  }

  protected onSort(key: string): void {
    const nextDirection: SortDirection =
      this.sortKey() === key && this.sortDirection() === 'asc' ? 'desc' : 'asc';

    this.sortChange.emit({ key, direction: nextDirection });
  }
}
