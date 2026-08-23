export interface PaginatedResponse<T> {
  items: readonly T[];
  nextCursor: string | null;
  hasMore: boolean;
}
