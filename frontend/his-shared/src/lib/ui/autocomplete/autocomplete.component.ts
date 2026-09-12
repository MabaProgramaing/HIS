import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, TemplateRef, contentChild, forwardRef, input, output, signal } from '@angular/core';
import { ControlValueAccessor, FormsModule, NG_VALUE_ACCESSOR } from '@angular/forms';
import { AutoCompleteModule } from 'primeng/autocomplete';

let nextId = 0;

/**
 * Thin wrapper over PrimeNG's p-autocomplete with the same label/required/hint/error markup and
 * layout as `gl-input` and `gl-select`, so a searchable reference-data picker sits in a form row
 * without its label drifting out of line with the fields beside it.
 *
 * Exists for the structured-data policy: reference data is chosen from a searchable list and the
 * record stores the identifier, never the text. So `forceSelection` is on by default -- typing
 * something that is not in the list leaves the control empty rather than storing a string that
 * looks like a value -- and the value handed to the form is the selected object (or null), never
 * the query. The host owns the search: it receives `(queryChange)` with the query and answers by setting
 * `[suggestions]`, which keeps this wrapper ignorant of where the options come from.
 */
@Component({
  selector: 'gl-autocomplete',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AutoCompleteModule, FormsModule, NgTemplateOutlet],
  template: `
    <div class="gl-autocomplete">
      @if (label()) {
        <label [for]="id" class="gl-autocomplete__label">
          {{ label() }}
          @if (required()) {
            <span class="gl-autocomplete__required" aria-hidden="true">*</span>
          }
        </label>
      }
      <p-autocomplete
        [inputId]="id"
        styleClass="gl-autocomplete__control"
        [suggestions]="suggestions()"
        [optionLabel]="optionLabel()"
        [placeholder]="placeholder()"
        [forceSelection]="forceSelection()"
        [dropdown]="dropdown()"
        [showClear]="showClear()"
        [minQueryLength]="minQueryLength()"
        [invalid]="!!errorMessage()"
        [ngModel]="value()"
        [disabled]="disabled()"
        fluid
        (completeMethod)="queryChange.emit($event.query)"
        (ngModelChange)="onValueChange($event)"
        (onBlur)="onTouched()"
      >
        <ng-template #item let-option>
          @if (optionTemplate(); as tpl) {
            <ng-container *ngTemplateOutlet="tpl; context: { $implicit: option }" />
          } @else {
            {{ displayOf(option) }}
          }
        </ng-template>
      </p-autocomplete>
      @if (errorMessage()) {
        <span class="gl-autocomplete__error">{{ errorMessage() }}</span>
      } @else if (hint()) {
        <span class="gl-autocomplete__hint">{{ hint() }}</span>
      }
    </div>
  `,
  styleUrl: './autocomplete.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => AutocompleteComponent),
      multi: true,
    },
  ],
})
export class AutocompleteComponent implements ControlValueAccessor {
  readonly id = `gl-autocomplete-${nextId++}`;

  readonly label = input<string>('');
  /** The candidates for the current query; the host sets these in answer to `(queryChange)`. */
  readonly suggestions = input<unknown[]>([]);
  /** Property of a suggestion to display. Omit when suggestions are plain strings. */
  readonly optionLabel = input<string | undefined>(undefined);
  readonly placeholder = input<string>('');
  readonly hint = input<string | null>(null);
  readonly errorMessage = input<string | null>(null);
  readonly required = input(false);
  /** Only a suggestion can be a value; free text that matches nothing is cleared. On by default -- see the class doc. */
  readonly forceSelection = input(true);
  /** A dropdown button that lists everything, for short reference lists nobody needs to type to find. */
  readonly dropdown = input(false);
  readonly showClear = input(false);
  readonly minQueryLength = input(1);

  /**
   * Optional row template -- `<ng-template #option let-item>...</ng-template>` inside the tag -- for
   * suggestions that need a second line (an expiry, a quantity) to be told apart.
   */
  readonly optionTemplate = contentChild<TemplateRef<unknown>>('option');

  /** The query to answer with `[suggestions]`. Emitted on every keystroke past `minQueryLength` and on the dropdown button. */
  readonly queryChange = output<string>();

  protected readonly value = signal<unknown>(null);
  protected readonly disabled = signal(false);

  // eslint-disable-next-line @typescript-eslint/no-empty-function -- replaced by registerOnChange before first use
  private onChange: (value: unknown) => void = () => {};
  // eslint-disable-next-line @typescript-eslint/no-empty-function -- replaced by registerOnTouched before first use
  protected onTouched: () => void = () => {};

  writeValue(value: unknown): void {
    this.value.set(value ?? null);
  }

  registerOnChange(fn: (value: unknown) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  protected displayOf(option: unknown): string {
    const key = this.optionLabel();

    if (key && option && typeof option === 'object') {
      return String((option as Record<string, unknown>)[key] ?? '');
    }

    return String(option ?? '');
  }

  protected onValueChange(value: unknown): void {
    // With forceSelection on, PrimeNG hands back the typed string until a suggestion is picked and
    // clears it on blur if nothing matched. The form must only ever see a selected object or null.
    const selected = typeof value === 'string' ? null : (value ?? null);
    this.value.set(selected);
    this.onChange(selected);
  }
}
