import type { FormGroup } from '@angular/forms';
import type { FormMode } from '../../contracts/state';

/**
 * Create/Edit are both writable; View disables the whole control tree. Deliberately NOT
 * `emitEvent: false` -- a dynamically-rendered field only learns its control got disabled via
 * `statusChanges` (see `DynamicFieldHostComponent`), so suppressing that event would disable the
 * FormGroup while leaving the rendered field looking enabled. `valueChanges` firing alongside is
 * harmless: disable()/enable() never change a control's actual value or its `dirty` flag.
 * Phase 2 scope: blanket on/off. Per-field overrides are `permissions`, a later phase.
 */
export function applyFormMode(form: FormGroup, mode: FormMode): void {
  if (mode === 'view') {
    form.disable();
  } else {
    form.enable();
  }
}
