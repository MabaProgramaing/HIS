/**
 * Separates what the user sees (`toDisplay`) from what goes out on submission (`toSubmission`).
 * Architecture decision #15: most primitive fields don't need this at all (control value already
 * IS the display and submission value) -- only a field whose control value isn't directly
 * presentable or submittable as-is implements one. `autocomplete-field` is the first consumer: its
 * control value is a selected entity's id, its display value is that entity's label.
 */
export interface ValueAdapterContract<TControl, TDisplay, TSubmission = TControl> {
  toDisplay(control: TControl): TDisplay | null;
  toSubmission(control: TControl): TSubmission;
}
