import { ChangeDetectionStrategy, Component, type TemplateRef, computed, effect, inject, input, viewChild } from '@angular/core';
import type { FormControl, FormGroup } from '@angular/forms';
import type { FieldDefinition, FormDefinition } from '../../../contracts/configuration';
import type { FieldRegistryEntry } from '../../../contracts/registry';
import type { FormMode } from '../../../contracts/state';
import { normalizeFormDefinition } from '../../configuration';
import { DynamicFormGridComponent } from '../../layout/grid';
import { applyFormMode } from '../../modes';
import { FieldRegistryService } from '../../registries/field-registry';
import { DynamicFieldHostComponent } from './dynamic-field-host.component';

interface ResolvedField {
  readonly key: string;
  readonly colSpan: number;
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
 * `[mode]` to `handle.mode()` to keep rendering in sync with a handle's own mode switches.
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

  readonly definition = input.required<FormDefinition>();
  readonly form = input.required<FormGroup>();
  readonly mode = input<FormMode>('create');

  protected readonly fieldCellTemplate = viewChild.required<TemplateRef<{ $implicit: ResolvedField }>>('fieldCell');

  protected readonly resolvedFields = computed<readonly ResolvedField[]>(() => {
    const normalized = normalizeFormDefinition(this.definition());

    return normalized.fields.map((field) => ({
      key: field.key,
      colSpan: field.colSpan ?? 12,
      entry: this.registry.resolve(field.fieldType),
      definition: field,
    }));
  });

  constructor() {
    effect(() => applyFormMode(this.form(), this.mode()));
  }

  protected controlFor(key: string): FormControl {
    const control = this.form().get(key);

    if (!control) {
      throw new Error(`Form has no control for field "${key}" -- check the FormDefinition and the FormGroup agree on field keys.`);
    }

    return control as FormControl;
  }
}
