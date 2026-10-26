import type { FormGroup } from '@angular/forms';

/**
 * One row of a repeatable section, paired with a STABLE id that survives reorder/add/remove --
 * never the row's array index, which remaps the instant anything shifts (architecture §7.5: "full
 * nested and repeatable capabilities are first-class"; risk register: "repeatable row state
 * mixing after reorder" -> "stable item keys, path tracking"). `group` is the SAME `FormGroup`
 * instance for the row's whole lifetime -- reordering an `ArrayItem` must never rebuild its group,
 * or every validator/dirty-state/subscription on it is silently lost.
 */
export interface ArrayItem {
  readonly itemId: string;
  readonly group: FormGroup;
}
