import { ChangeDetectionStrategy, Component, computed, forwardRef, input } from '@angular/core';
import { NG_VALUE_ACCESSOR } from '@angular/forms';
import { TextareaModule } from 'primeng/textarea';
import { BaseFieldComponent, FieldShellComponent, describedByErrorId, nextFieldInstanceId } from '../field-core';

/**
 * A multi-line text field backed by PrimeNG's `pTextarea` directive (survey: 74 usages / 44
 * files, always a raw `&lt;textarea pTextarea&gt;`, never wrapped by a reusable component before
 * this). Genuine narrative text (notes, comments, findings) under the structured-data policy --
 * not a substitute for a lookup a `select-field`/`autocomplete-field` should hold instead.
 *
 * `Textarea` has no PrimeNG-managed `disabled` input (unlike the other wrapped controls here) --
 * it only adds auto-resize/invalid-state styling to a plain `&lt;textarea&gt;`, so `disabled` is
 * bound as the native HTML attribute, same as `text-field`'s native `&lt;input&gt;`.
 */
@Component({
  selector: 'pf-textarea-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TextareaModule, FieldShellComponent],
  template: `
    <pf-field-shell [controlId]="id" [label]="label()" [required]="required()" [errorMessage]="errorMessage()" [errorId]="describedBy()">
      <textarea
        pTextarea
        [id]="id"
        fluid
        [rows]="rows()"
        [autoResize]="autoResize()"
        [placeholder]="placeholder()"
        [value]="value()"
        [disabled]="disabled()"
        [invalid]="!!errorMessage()"
        [attr.aria-describedby]="describedBy()"
        (input)="onInput($event)"
        (blur)="onTouched()"
      ></textarea>
    </pf-field-shell>
  `,
  styleUrl: './textarea-field.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => TextareaFieldComponent),
      multi: true,
    },
  ],
})
export class TextareaFieldComponent extends BaseFieldComponent<string> {
  protected readonly id = nextFieldInstanceId('pf-textarea-field');

  readonly placeholder = input<string>('');
  readonly rows = input(3);
  /** On by default: a narrative that scrolls inside a fixed box hides what was already typed. */
  readonly autoResize = input(true);

  protected readonly describedBy = computed(() => describedByErrorId(this.id, !!this.errorMessage()));

  protected override defaultValue(): string {
    return '';
  }

  protected onInput(event: Event): void {
    this.emitValue((event.target as HTMLTextAreaElement).value);
  }
}
