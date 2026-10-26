import { type Signal, signal } from '@angular/core';
import type { FormGroup } from '@angular/forms';
import type { Subscription } from 'rxjs';
import type { FormDefinition } from '../../../contracts/configuration';
import type { DraftIdentity, DraftRecord, DraftRecoveryPolicy, DraftStorage, DraftSyncTransport } from '../../../contracts/draft';
import { createAutosaveController } from '../autosave';
import { type DraftSaveStatus, createDraftRuntimeState } from '../draft-state';
import { buildDraftId } from '../draft-identity';
import { type DraftRecoveryOutcome, recoverDraft } from '../recovery';
import { DEFAULT_RECOVERY_POLICY } from '../policies';
import { excludeSensitiveFields } from '../sensitive-field-exclusions';

export interface DraftCoordinatorConfig {
  readonly form: FormGroup;
  readonly definition: FormDefinition;
  readonly identity: DraftIdentity;
  readonly storage: DraftStorage;
  readonly recoveryPolicy?: DraftRecoveryPolicy;
  readonly autosaveDebounceMs?: number;
  /** The record's version this form started from -- `null` for a fresh Create, nothing to version against. Needed for later conflict detection against the then-current server version. */
  readonly baseVersion?: string | null;
  readonly syncTransport?: DraftSyncTransport;
}

export interface DraftCoordinator {
  readonly recovery: Signal<DraftRecoveryOutcome | null>;
  readonly saveStatus: Signal<DraftSaveStatus>;
  /** Applies a `'needs-confirmation'` draft the host decided to accept. A no-op once there's nothing pending. */
  applyRecoveredValue(): void;
  /** Explicit discard: drops any pending draft and deletes it from storage. Distinct from `dispose()` -- closing a form is not the same as discarding its draft (architecture §7.7). */
  discard(): void;
  dispose(): void;
}

/**
 * Ties autosave + recovery + sensitive-field exclusion + optional server sync into one per-form
 * instance (architecture §7.7's "draft coordinator"). `'auto'` policy restores immediately once
 * loaded; `'prompt'` holds the draft for `applyRecoveredValue()`/`discard()` to resolve; an
 * incompatible-schema or `'discard'`-policy draft is dropped outright, never offered.
 */
export function createDraftCoordinator(config: DraftCoordinatorConfig): DraftCoordinator {
  const { form, definition, identity, storage } = config;
  const policy = config.recoveryPolicy ?? DEFAULT_RECOVERY_POLICY;
  const draftId = buildDraftId(identity);
  const runtimeState = createDraftRuntimeState();
  const recovery = signal<DraftRecoveryOutcome | null>(null);
  let pendingDraft: DraftRecord | null = null;

  const loadSubscription: Subscription = storage.load(draftId).subscribe((draft) => {
    const outcome = recoverDraft(draft, definition, policy);
    recovery.set(outcome);

    if (outcome.kind === 'restored') {
      form.patchValue(outcome.value);
    } else if (outcome.kind === 'needs-confirmation') {
      pendingDraft = outcome.draft;
    }
  });

  const autosave = createAutosaveController(
    form,
    (value) => {
      const record: DraftRecord = {
        identity,
        formVersion: definition.version ?? '',
        value: excludeSensitiveFields(value, definition),
        savedAt: new Date().toISOString(),
        baseVersion: config.baseVersion ?? null,
      };

      storage.save(draftId, record).subscribe(() => runtimeState.setSaveStatus('saved-locally'));

      if (config.syncTransport) {
        runtimeState.setSaveStatus('syncing');
        config.syncTransport.push(record).subscribe({
          next: () => runtimeState.setSaveStatus('synced'),
          error: () => runtimeState.setSaveStatus('sync-failed'),
        });
      }
    },
    config.autosaveDebounceMs,
  );

  return {
    recovery: recovery.asReadonly(),
    saveStatus: runtimeState.saveStatus,
    applyRecoveredValue: () => {
      if (!pendingDraft) {
        return;
      }

      form.patchValue(pendingDraft.value);
      pendingDraft = null;
    },
    discard: () => {
      pendingDraft = null;
      storage.delete(draftId).subscribe();
    },
    dispose: () => {
      autosave.dispose();
      loadSubscription.unsubscribe();
    },
  };
}
