/** Matches the backend's PagedResult<T> -- the offset-pagination counterpart to PaginatedResponse's cursor pagination. */
export interface OffsetPagedResponse<T> {
  items: readonly T[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
}
