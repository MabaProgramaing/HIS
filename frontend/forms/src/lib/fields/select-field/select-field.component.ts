import { ChangeDetectionStrategy, Component, computed, forwardRef, input } from '@angular/core';
import { FormsModule, NG_VALUE_ACCESSOR } from '@angular/forms';
import type { SelectChangeEvent } from 'primeng/select';
import { SelectModule } from 'primeng/select';
import type { FieldOption } from '../../contracts/data-source';
import { BaseFieldComponent, FieldShellComponent, describedByErrorId, nextFieldInstanceId } from '../field-core';

/**
 * A fixed, eagerly-supplied reference-data picker for choosing ONE option -- the single-select
 * sibling of `multi-select-field`. By far the most common field shape across the existing system
 * (survey: 237 `p-select` usages / 85 files, standardized today by `his-shared`'s `gl-select`).
 */
@Component({
  selector: 'pf-select-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SelectModule, FormsModule, FieldShellComponent],
  template: `
    <pf-field-shell [controlId]="id" [label]="label()" [required]="required()" [errorMessage]="errorMessage()" [errorId]="describedBy()">
      <p-select
        [inputId]="id"
        fluid
        [options]="mutableOptions()"
        optionLabel="label"
        optionValue="id"
        [filter]="filter()"
        [showClear]="showClear()"
        [placeholder]="placeholder()"
        [disabled]="disabled()"
        [invalid]="!!errorMessage()"
        [ngModel]="value()"
        [attr.aria-describedby]="describedBy()"
        (onChange)="onSelectionChange($event)"
        (onClear)="emitValue(null)"
        (onBlur)="onTouched()"
      />
    </pf-field-shell>
  `,
  styleUrl: './select-field.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => SelectFieldComponent),
      multi: true,
    },
  ],
})
export class SelectFieldComponent extends BaseFieldComponent<string | null> {
  protected readonly id = nextFieldInstanceId('pf-select-field');

  readonly placeholder = input<string>('');
  readonly options = input.required<readonly FieldOption[]>();
  readonly filter = input(false);
  readonly showClear = input(false);

  protected readonly describedBy = computed(() => describedByErrorId(this.id, !!this.errorMessage()));
  /** `p-select`'s `options` input wants a mutable `any[]` -- copy out of the readonly contract rather than relax it. */
  protected readonly mutableOptions = computed(() => [...this.options()]);

  protected override defaultValue(): string | null {
    return null;
  }

  protected onSelectionChange(event: SelectChangeEvent): void {
    this.emitValue(event.value ?? null);
  }
}
