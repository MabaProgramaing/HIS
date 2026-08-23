export interface PaginatedResponse<T> {
  items: readonly T[];
  totalCount: number;
  nextCursor: string | null;
}
