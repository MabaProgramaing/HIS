import { ChangeDetectionStrategy, Component, computed, forwardRef, input } from '@angular/core';
import { NG_VALUE_ACCESSOR } from '@angular/forms';
import { InputTextModule } from 'primeng/inputtext';
import { BaseFieldComponent, FieldShellComponent, describedByErrorId, nextFieldInstanceId } from '../field-core';

/** A single-line text/email/password field -- the canonical standalone field: no data source, no value adapter, just CVA + the shared shell. */
@Component({
  selector: 'pf-text-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, FieldShellComponent],
  template: `
    <pf-field-shell [controlId]="id" [label]="label()" [required]="required()" [errorMessage]="errorMessage()" [errorId]="describedBy()">
      <input
        pInputText
        [id]="id"
        fluid
        [type]="type()"
        [placeholder]="placeholder()"
        [value]="value()"
        [disabled]="disabled()"
        [invalid]="!!errorMessage()"
        [dir]="dir()"
        [attr.maxlength]="maxLength()"
        [attr.aria-describedby]="describedBy()"
        (input)="onInput($event)"
        (blur)="onTouched()"
      />
    </pf-field-shell>
  `,
  styleUrl: './text-field.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => TextFieldComponent),
      multi: true,
    },
  ],
})
export class TextFieldComponent extends BaseFieldComponent<string> {
  protected readonly id = nextFieldInstanceId('pf-text-field');

  readonly type = input<'text' | 'email' | 'password'>('text');
  readonly placeholder = input<string>('');
  readonly dir = input<'ltr' | 'rtl' | 'auto'>('auto');
  /** The native HTML `maxlength` attribute -- a typing-time hint, not validation; pair with `Validators.maxLength` for the real constraint. */
  readonly maxLength = input<number | undefined>(undefined);

  protected readonly describedBy = computed(() => describedByErrorId(this.id, !!this.errorMessage()));

  protected override defaultValue(): string {
    return '';
  }

  protected onInput(event: Event): void {
    this.emitValue((event.target as HTMLInputElement).value);
  }
}
