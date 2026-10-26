import type { FormGroup } from '@angular/forms';
import { type Subscription, debounceTime } from 'rxjs';

export interface AutosaveController {
  /** Forces an immediate save, bypassing the debounce -- e.g. on page unload, where waiting for the debounce would lose the last keystroke. */
  flush(): void;
  dispose(): void;
}

/**
 * Saves on every change, debounced -- architecture §7.7: "auto-save writes after changes with a
 * bounded debounce and flush strategy." An abrupt termination within the debounce window can
 * still lose the very last keystroke; that's a documented limit of debounced autosave, not a bug
 * here -- call `flush()` from a `beforeunload`/navigation-guard hook to shrink that window to
 * zero for the one moment it matters most.
 */
export function createAutosaveController(form: FormGroup, save: (value: Record<string, unknown>) => void, debounceMs = 800): AutosaveController {
  const subscription: Subscription = form.valueChanges.pipe(debounceTime(debounceMs)).subscribe(() => save(form.getRawValue()));

  return {
    flush: () => save(form.getRawValue()),
    dispose: () => subscription.unsubscribe(),
  };
}
