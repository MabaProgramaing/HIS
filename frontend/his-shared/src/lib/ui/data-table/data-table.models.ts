export interface DataTableColumn<T> {
  key: string;
  header: string;
  sortable?: boolean;
  cell?: (row: T) => string;
}

export type SortDirection = 'asc' | 'desc';

export interface SortChange {
  key: string;
  direction: SortDirection;
}
