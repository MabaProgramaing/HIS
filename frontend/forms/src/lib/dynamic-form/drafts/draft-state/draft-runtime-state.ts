import { type Signal, signal } from '@angular/core';

/** Distinguishes local save, queued sync, synced, and failed sync (architecture §7.7) -- a UI binds directly to this for a "Saved" / "Syncing..." / "Sync failed" indicator. */
export type DraftSaveStatus = 'idle' | 'saved-locally' | 'syncing' | 'synced' | 'sync-failed';

export interface DraftRuntimeState {
  readonly saveStatus: Signal<DraftSaveStatus>;
  setSaveStatus(status: DraftSaveStatus): void;
}

export function createDraftRuntimeState(): DraftRuntimeState {
  const saveStatus = signal<DraftSaveStatus>('idle');

  return {
    saveStatus: saveStatus.asReadonly(),
    setSaveStatus: (status) => saveStatus.set(status),
  };
}
