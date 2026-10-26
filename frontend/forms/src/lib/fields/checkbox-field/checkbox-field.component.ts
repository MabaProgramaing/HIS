import { ChangeDetectionStrategy, Component, computed, forwardRef } from '@angular/core';
import { FormsModule, NG_VALUE_ACCESSOR } from '@angular/forms';
import type { CheckboxChangeEvent } from 'primeng/checkbox';
import { CheckboxModule } from 'primeng/checkbox';
import { BaseFieldComponent, FieldShellComponent, describedByErrorId, nextFieldInstanceId } from '../field-core';

/**
 * A single boolean toggle backed by PrimeNG's `p-checkbox` (`binary` mode). Unlike every other
 * field here, the label sits INLINE next to the control rather than above it -- `pf-field-shell`'s
 * label-above-control layout reads as a floating label over a tiny checkbox, so this field skips
 * the shell's own label and renders its own inline one, keeping only the shell's error slot.
 */
@Component({
  selector: 'pf-checkbox-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CheckboxModule, FormsModule, FieldShellComponent],
  template: `
    <pf-field-shell [controlId]="id" [errorMessage]="errorMessage()" [errorId]="describedBy()">
      <label [for]="id" class="pf-checkbox-field__row">
        <p-checkbox
          [inputId]="id"
          [binary]="true"
          [disabled]="disabled()"
          [invalid]="!!errorMessage()"
          [ngModel]="value()"
          [attr.aria-describedby]="describedBy()"
          (onChange)="onCheckboxChange($event)"
          (onBlur)="onTouched()"
        />
        <span class="pf-checkbox-field__label">
          {{ label() }}
          @if (required()) {
            <span class="pf-checkbox-field__required" aria-hidden="true">*</span>
          }
        </span>
      </label>
    </pf-field-shell>
  `,
  styleUrl: './checkbox-field.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => CheckboxFieldComponent),
      multi: true,
    },
  ],
})
export class CheckboxFieldComponent extends BaseFieldComponent<boolean> {
  protected readonly id = nextFieldInstanceId('pf-checkbox-field');

  protected readonly describedBy = computed(() => describedByErrorId(this.id, !!this.errorMessage()));

  protected override defaultValue(): boolean {
    return false;
  }

  protected onCheckboxChange(event: CheckboxChangeEvent): void {
    this.emitValue(!!event.checked);
  }
}
