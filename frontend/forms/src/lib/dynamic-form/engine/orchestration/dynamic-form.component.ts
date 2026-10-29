import { ChangeDetectionStrategy, Component, DestroyRef, type TemplateRef, computed, effect, inject, input, signal, viewChild } from '@angular/core';
import type { FormControl, FormGroup } from '@angular/forms';
import type { Subscription } from 'rxjs';
import { isArrayFieldDefinition } from '../../../contracts/collection';
import type { FieldDefinition, FormDefinition } from '../../../contracts/configuration';
import type { FieldRegistryEntry } from '../../../contracts/registry';
import type { FieldRule, FieldValueReaction } from '../../../contracts/rule';
import type { FormMode } from '../../../contracts/state';
import { normalizeFormDefinition } from '../../configuration';
import { DynamicFormGridComponent } from '../../layout/grid';
import { FieldRegistryService } from '../../registries/field-registry';
import { applyResolvedFieldStates, applyValueReactions, detectRuleCycles, type FieldRuleStateTracker, trackFieldRuleStates } from '../../rules';
import { DynamicFieldHostComponent } from './dynamic-field-host.component';

interface ResolvedField {
  readonly key: string;
  readonly colSpan: number | null;
  readonly entry: FieldRegistryEntry;
  readonly definition: FieldDefinition;
}

/**
 * Renders a `FormDefinition` against a caller-supplied `FormGroup`, resolving each field's
 * component through the registry and bridging it to its control -- the one renderer every
 * presentation (Dialog/Drawer/Page/Inline) hosts identically (architecture Phase 2 gate: "the
 * same field works identically directly and dynamically, in all presentations").
 *
 * Works with a plain `FormGroup` someone else built, or with the `FormGroup` inside a
 * `FormInstanceHandle` from `FormService` -- this component owns no lifecycle of its own; bind
 * `[mode]` to `handle.mode()` to keep rendering in sync with a handle's own mode switches. If
 * `FormService` was also given `rules`/`valueReactions`, pass the SAME arrays here too, so
 * rendering and the handle's own active-payload filtering agree on what's hidden.
 */
@Component({
  selector: 'pf-dynamic-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DynamicFormGridComponent, DynamicFieldHostComponent],
  template: `
    <pf-dynamic-form-grid [items]="resolvedFields()" [cellTemplate]="fieldCellTemplate()" />
    <ng-template #fieldCell let-field>
      <pf-dynamic-field-host [entry]="field.entry" [definition]="field.definition" [control]="controlFor(field.key)" />
    </ng-template>
  `,
})
export class DynamicFormComponent {
  private readonly registry = inject(FieldRegistryService);
  private readonly destroyRef = inject(DestroyRef);

  readonly definition = input.required<FormDefinition>();
  readonly form = input.required<FormGroup>();
  readonly mode = input<FormMode>('create');
  readonly rules = input<readonly FieldRule[]>([]);
  readonly valueReactions = input<readonly FieldValueReaction[]>([]);

  protected readonly fieldCellTemplate = viewChild.required<TemplateRef<{ $implicit: ResolvedField }>>('fieldCell');

  // A plain field, deliberately NOT read inside the effect that writes `ruleTracker` below --
  // reading a signal you also write, in the same effect, makes that effect depend on itself and
  // loops forever (confirmed: this was a real infinite-loop bug caught by a hanging test). Only
  // code OUTSIDE that effect (the third effect, `resolvedFields`) reads the signal reactively.
  private currentRuleTracker: FieldRuleStateTracker | null = null;
  private readonly ruleTracker = signal<FieldRuleStateTracker | null>(null);
  private readonly ruleStates = computed(() => this.ruleTracker()?.states() ?? new Map());
  private reactionSubscriptions: Subscription[] = [];

  protected readonly resolvedFields = computed<readonly ResolvedField[]>(() => {
    const normalized = normalizeFormDefinition(this.definition());
    const ruleStates = this.ruleStates();

    return normalized.fields
      // Array fields get a real FormArray from buildFormGroup (collections/form-array) but aren't
      // rendered by this engine yet -- that's a separate, not-yet-built repeatable-section
      // component; skip them here rather than fail trying to resolve a non-existent `fieldType`.
      .filter((field): field is FieldDefinition => !isArrayFieldDefinition(field))
      .filter((field) => ruleStates.get(field.key)?.visible !== false)
      .map((field) => ({
        key: field.key,
        colSpan: field.colSpan ?? null,
        entry: this.registry.resolve(field.fieldType),
        definition: field,
      }));
  });

  constructor() {
    effect(() => {
      const form = this.form();
      const rules = this.rules();

      detectRuleCycles(rules);
      this.currentRuleTracker?.dispose();
      this.currentRuleTracker = trackFieldRuleStates(form, rules);
      this.ruleTracker.set(this.currentRuleTracker);

      this.reactionSubscriptions.forEach((subscription) => subscription.unsubscribe());
      this.reactionSubscriptions = applyValueReactions(form, this.valueReactions());
    });

    effect(() => {
      applyResolvedFieldStates(this.form(), normalizeFormDefinition(this.definition()), this.mode(), this.ruleStates());
    });

    this.destroyRef.onDestroy(() => {
      this.currentRuleTracker?.dispose();
      this.reactionSubscriptions.forEach((subscription) => subscription.unsubscribe());
    });
  }

  protected controlFor(key: string): FormControl {
    const control = this.form().get(key);

    if (!control) {
      throw new Error(`Form has no control for field "${key}" -- check the FormDefinition and the FormGroup agree on field keys.`);
    }

    return control as FormControl;
  }
}
