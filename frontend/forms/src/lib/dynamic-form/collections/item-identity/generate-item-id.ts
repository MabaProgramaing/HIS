let nextItemId = 0;

/** A stable id for one repeatable-row `ArrayItem`, assigned once at creation and never reassigned. */
export function generateItemId(prefix = 'item'): string {
  return `${prefix}-${nextItemId++}`;
}
