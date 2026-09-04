export interface PaginatedResponse<T> {
  items: readonly T[];
  nextCursor: string | null;
  hasMore: boolean;

  /**
   * How many rows match the filters across every page, when the endpoint counts them.
   *
   * Undefined means the endpoint does not count -- treat that as unknown, never as zero, and never
   * fall back to `items.length`. Counting the rows you were handed reports the page size, which
   * looks like a total and is not one: that defect shipped on six inventory screens, including a
   * recall page that summed one page of blocked quantities and presented it as the facility's total
   * exposure.
   */
  totalCount?: number;
}
