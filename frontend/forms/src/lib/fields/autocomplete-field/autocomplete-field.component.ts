import { ChangeDetectionStrategy, Component, computed, forwardRef, input, signal } from '@angular/core';
import { FormsModule, NG_VALUE_ACCESSOR } from '@angular/forms';
import type { AutoCompleteCompleteEvent, AutoCompleteSelectEvent } from 'primeng/autocomplete';
import { AutoCompleteModule } from 'primeng/autocomplete';
import type { AsyncFieldContract } from '../../contracts/field';
import type { FieldOption, FieldOptionSource } from '../../contracts/data-source';
import { BaseFieldComponent, FieldShellComponent, describedByErrorId, nextFieldInstanceId } from '../field-core';

/**
 * A searchable reference-data picker backed by a `FieldOptionSource` the field calls directly --
 * the architecture's example of a field distinguishing control value (the selected option's `id`,
 * what this field's CVA actually holds/emits), display value (the option's `label`, what the user
 * sees), and submission value (the same `id`, §7.1). Only a confirmed selection (`onSelect`) or a
 * clear commits a value; free-typed text that matches nothing is never stored, consistent with the
 * project-wide structured-data policy (reference data is selected, never typed in as text).
 */
@Component({
  selector: 'pf-autocomplete-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AutoCompleteModule, FormsModule, FieldShellComponent],
  template: `
    <pf-field-shell [controlId]="id" [label]="label()" [required]="required()" [errorMessage]="errorMessage()" [errorId]="describedBy()">
      <p-autocomplete
        [inputId]="id"
        fluid
        [suggestions]="suggestions()"
        optionLabel="label"
        [placeholder]="placeholder()"
        [forceSelection]="true"
        [showClear]="true"
        [disabled]="disabled()"
        [invalid]="!!errorMessage()"
        [ngModel]="selectedOption()"
        [attr.aria-describedby]="describedBy()"
        (completeMethod)="onSearch($event)"
        (onSelect)="onSelect($event)"
        (onClear)="onClear()"
        (onBlur)="onTouched()"
      />
      @if (loading()) {
        <span class="pf-autocomplete-field__searching">{{ searchingLabel() }}</span>
      }
    </pf-field-shell>
  `,
  styleUrl: './autocomplete-field.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => AutocompleteFieldComponent),
      multi: true,
    },
  ],
})
export class AutocompleteFieldComponent extends BaseFieldComponent<string | null> implements AsyncFieldContract<string | null> {
  protected readonly id = nextFieldInstanceId('pf-autocomplete-field');

  readonly placeholder = input<string>('');
  readonly searchingLabel = input('Searching…');
  /** Supplies/resolves this field's own options -- see `FieldOptionSource`. Required: a field with nothing to search against isn't meaningful. */
  readonly source = input.required<FieldOptionSource>();

  protected readonly describedBy = computed(() => describedByErrorId(this.id, !!this.errorMessage()));
  protected readonly suggestions = signal<FieldOption[]>([]);

  private readonly internalLoading = signal(false);
  readonly loading = this.internalLoading.asReadonly();

  protected readonly selectedOption = signal<FieldOption | null>(null);

  protected override defaultValue(): string | null {
    return null;
  }

  override writeValue(id: string | null): void {
    super.writeValue(id);

    if (id === null) {
      this.selectedOption.set(null);
      return;
    }

    this.source()
      .resolveById(id)
      .subscribe((option) => this.selectedOption.set(option));
  }

  protected onSearch(event: AutoCompleteCompleteEvent): void {
    this.internalLoading.set(true);

    this.source()
      .search(event.query)
      .subscribe((options) => {
        this.suggestions.set([...options]);
        this.internalLoading.set(false);
      });
  }

  protected onSelect(event: AutoCompleteSelectEvent): void {
    const option = event.value as FieldOption;
    this.selectedOption.set(option);
    this.emitValue(option.id);
  }

  protected onClear(): void {
    this.selectedOption.set(null);
    this.emitValue(null);
  }
}
