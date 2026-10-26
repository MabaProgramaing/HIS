let nextFieldId = 0;

/** A stable per-instance id for wiring a field's native control to its `<label for>` and `aria-describedby`. */
export function nextFieldInstanceId(prefix: string): string {
  return `${prefix}-${nextFieldId++}`;
}
