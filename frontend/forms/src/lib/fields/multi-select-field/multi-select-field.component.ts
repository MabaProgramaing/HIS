import { ChangeDetectionStrategy, Component, computed, forwardRef, input } from '@angular/core';
import { FormsModule, NG_VALUE_ACCESSOR } from '@angular/forms';
import type { MultiSelectChangeEvent } from 'primeng/multiselect';
import { MultiSelectModule } from 'primeng/multiselect';
import type { FieldOption } from '../../contracts/data-source';
import { BaseFieldComponent, FieldShellComponent, describedByErrorId, nextFieldInstanceId } from '../field-core';

/**
 * A fixed, eagerly-supplied reference-data picker for choosing several options at once (e.g. a
 * user's roles). Unlike `autocomplete-field`'s searched `FieldOptionSource`, a multi-select's
 * whole option set is handed over up front via `options` -- the right shape when the reference
 * list is small enough to load once, matching the project's structured-data policy the same way:
 * the control value is always the selected options' `id`s, never free text.
 */
@Component({
  selector: 'pf-multi-select-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MultiSelectModule, FormsModule, FieldShellComponent],
  template: `
    <pf-field-shell [controlId]="id" [label]="label()" [required]="required()" [errorMessage]="errorMessage()" [errorId]="describedBy()">
      <p-multiselect
        [inputId]="id"
        fluid
        [options]="mutableOptions()"
        optionLabel="label"
        optionValue="id"
        display="chip"
        [filter]="true"
        [placeholder]="placeholder()"
        [disabled]="disabled()"
        [invalid]="!!errorMessage()"
        [ngModel]="value()"
        [attr.aria-describedby]="describedBy()"
        (onChange)="onSelectionChange($event)"
        (onBlur)="onTouched()"
      />
    </pf-field-shell>
  `,
  styleUrl: './multi-select-field.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => MultiSelectFieldComponent),
      multi: true,
    },
  ],
})
export class MultiSelectFieldComponent extends BaseFieldComponent<readonly string[]> {
  protected readonly id = nextFieldInstanceId('pf-multi-select-field');

  readonly placeholder = input<string>('');
  readonly options = input.required<readonly FieldOption[]>();

  protected readonly describedBy = computed(() => describedByErrorId(this.id, !!this.errorMessage()));
  /** `p-multiselect`'s `options` input wants a mutable `any[]` -- copy out of the readonly contract rather than relax it. */
  protected readonly mutableOptions = computed(() => [...this.options()]);

  protected override defaultValue(): readonly string[] {
    return [];
  }

  /**
   * Deliberately NOT named `onChange` -- `BaseFieldComponent` already owns an instance property
   * of that exact name (the CVA callback `registerOnChange` installs), and a same-named method
   * on this subclass would shadow it, so `(onChange)="onChange($event)"` would silently call the
   * CVA callback directly with the raw PrimeNG event instead of this handler.
   */
  protected onSelectionChange(event: MultiSelectChangeEvent): void {
    this.emitValue([...(event.value as string[])]);
  }
}
