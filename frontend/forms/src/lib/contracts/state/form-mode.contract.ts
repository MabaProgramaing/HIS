/** Create/Edit are both writable; View disables the whole control tree. Folded into `rules/availability`'s `applyResolvedFieldStates`, which combines mode with rule-driven disabled/hidden state in one pass rather than disabling the tree separately. */
export type FormMode = 'create' | 'edit' | 'view';
