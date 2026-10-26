import type { FormGroup } from '@angular/forms';
import type { Subscription } from 'rxjs';
import type { FieldValueReaction } from '../../../contracts/rule';

/**
 * Wires each reaction to recompute on every form change and push its target's value when it
 * actually differs -- a system-driven write, so it never marks the target dirty (only a real user
 * edit does, see `DynamicFieldHostComponent`). Recomputing on every change rather than only on
 * `dependsOn`'s own fields is a deliberate Phase 3 simplification: the write-only-if-different
 * guard already prevents an infinite loop, so the extra recomputes cost nothing but aren't
 * optimal for a large form -- a later phase can narrow the subscription per `dependsOn` field.
 */
export function applyValueReactions(form: FormGroup, reactions: readonly FieldValueReaction[]): Subscription[] {
  return reactions.map((reaction) =>
    form.valueChanges.subscribe(() => {
      const target = form.get(reaction.targetKey);

      if (!target) {
        return;
      }

      const next = reaction.computeValue(form.getRawValue());

      if (next !== target.value) {
        target.setValue(next);
      }
    }),
  );
}
