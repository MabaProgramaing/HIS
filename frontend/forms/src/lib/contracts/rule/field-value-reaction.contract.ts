/** A system-driven value: recomputes `targetKey`'s value from the form's current raw values whenever anything changes. Never marks the target dirty -- that's reserved for a real user edit. */
export interface FieldValueReaction {
  readonly targetKey: string;
  readonly dependsOn: readonly string[];
  computeValue(values: Readonly<Record<string, unknown>>): unknown;
}
