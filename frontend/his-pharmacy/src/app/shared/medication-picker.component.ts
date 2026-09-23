import { ChangeDetectionStrategy, Component, forwardRef, inject, input, output, signal } from '@angular/core';
import { ControlValueAccessor, FormsModule, NG_VALUE_ACCESSOR } from '@angular/forms';
import { AutocompleteComponent } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { MedicationConceptLookup } from '../medications/medication.models';
import { MedicationService } from '../medications/medication.service';
import { LasaAdvisory } from '../high-alert/high-alert.models';
import { HighAlertService } from '../high-alert/high-alert.service';

/**
 * THE medication picker (spec §7, HIS-071): `gl-autocomplete` over the server-side medication search
 * -- code, generic name in both languages, brand names, synonyms and therapeutic class -- capped at
 * twenty rows, so no screen ever loads the catalogue into a dropdown. The value is the selected
 * lookup row or null, never text.
 *
 * Every row renders the safety marks a pharmacist must see while choosing (controlled, high-alert,
 * hazardous, non-formulary). Where an approved look-alike group covers the medicine (HIS-086), the
 * row prints the **approved tall-man spelling** instead of the plain name and names what it is
 * confusable with -- because "vinCRIStine, not vinBLAStine" is the only form of that warning anybody
 * reads while typing.
 */
@Component({
  selector: 'his-pharmacy-medication-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AutocompleteComponent, FormsModule, TranslatePipe],
  template: `
    <gl-autocomplete
      [label]="label()"
      [required]="required()"
      [placeholder]="placeholder() || ('medicationPicker.placeholder' | translate)"
      [hint]="hint()"
      [errorMessage]="errorMessage()"
      [suggestions]="suggestions()"
      [showClear]="true"
      optionLabel="genericNameEn"
      [ngModel]="value()"
      [disabled]="disabled()"
      (ngModelChange)="select($event)"
      (queryChange)="search($event)"
    >
      <ng-template #option let-item>
        <div class="medication-picker__option" [attr.data-lasa-group]="item.lasaGroupItemId" [attr.data-concept-id]="item.id">
          <span class="medication-picker__name">
            {{ advisories()[item.id]?.displayName || item.genericNameEn }}
            @if (item.strengthDisplay) {
              <span class="medication-picker__strength">{{ item.strengthDisplay }}</span>
            }
            @if (item.genericNameAr) {
              <span class="medication-picker__name-ar"> · {{ item.genericNameAr }}</span>
            }
          </span>
          <span class="medication-picker__meta">
            {{ item.code }}@if (item.doseForm) { · {{ item.doseForm }}}
            @if (item.isControlled) {
              <span class="medication-picker__mark medication-picker__mark--controlled">{{ 'medicationPicker.controlled' | translate }}</span>
            }
            @if (item.isHighAlert) {
              <span class="medication-picker__mark medication-picker__mark--high-alert">{{ 'medicationPicker.highAlert' | translate }}</span>
            }
            @if (item.isHazardous) {
              <span class="medication-picker__mark medication-picker__mark--hazardous">{{ 'medicationPicker.hazardous' | translate }}</span>
            }
            @if (item.lasaGroupItemId) {
              <span class="medication-picker__mark medication-picker__mark--lasa">{{ 'medicationPicker.lasa' | translate }}</span>
            }
            @if (item.formularyStatus === 'NonFormulary') {
              <span class="medication-picker__mark medication-picker__mark--non-formulary">{{ 'medicationPicker.nonFormulary' | translate }}</span>
            }
          </span>
          @if (advisories()[item.id]; as advisory) {
            @if (advisory.confusableWith.length) {
              <span class="medication-picker__lasa-warning">
                {{ 'medicationPicker.notThis' | translate }}:
                @for (other of advisory.confusableWith; track other.medicationConceptId) {
                  {{ other.displayName }}
                }
              </span>
            }
          }
        </div>
      </ng-template>
    </gl-autocomplete>
  `,
  styles: `
    .medication-picker__option {
      display: flex;
      flex-direction: column;
      gap: var(--gl-space-1);
    }

    // The pair warning: quiet enough not to shout on every row, loud enough to stop a hand.
    .medication-picker__lasa-warning {
      color: var(--gl-color-danger-fg);
      font-size: var(--gl-font-size-xs, 0.75rem);
      font-weight: var(--gl-font-weight-semibold);
    }

    .medication-picker__strength {
      margin-inline-start: var(--gl-space-1);
      font-weight: var(--gl-font-weight-medium);
    }

    .medication-picker__name-ar,
    .medication-picker__meta {
      color: var(--gl-color-neutral-fg);
      font-size: var(--gl-font-size-xs, 0.75rem);
    }

    .medication-picker__meta {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--gl-space-1);
    }

    .medication-picker__mark {
      padding-inline: var(--gl-space-1);
      border-radius: var(--gl-radius-sm);
      font-weight: var(--gl-font-weight-semibold);
      text-transform: uppercase;
      letter-spacing: 0.02em;
    }

    .medication-picker__mark--controlled {
      background: var(--gl-color-warning-bg);
      color: var(--gl-color-warning-fg);
    }

    .medication-picker__mark--high-alert,
    .medication-picker__mark--hazardous {
      background: var(--gl-color-danger-bg);
      color: var(--gl-color-danger-fg);
    }

    .medication-picker__mark--lasa {
      background: var(--gl-color-info-bg);
      color: var(--gl-color-info-fg);
    }

    .medication-picker__mark--non-formulary {
      background: var(--gl-color-neutral-bg);
      color: var(--gl-color-neutral-fg);
    }
  `,
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => MedicationPickerComponent),
      multi: true,
    },
  ],
})
export class MedicationPickerComponent implements ControlValueAccessor {
  private readonly medicationService = inject(MedicationService);
  private readonly highAlertService = inject(HighAlertService);

  readonly label = input('');
  readonly placeholder = input('');
  readonly hint = input<string | null>(null);
  readonly errorMessage = input<string | null>(null);
  readonly required = input(false);
  /** Restrict the search: controlled substances only, or one therapeutic class. */
  readonly isControlled = input<boolean | undefined>(undefined);
  readonly therapeuticClassItemId = input<string | undefined>(undefined);
  readonly includeInactive = input(false);

  /** Fires with the chosen row (or null on clear) in addition to the form-control value, for hosts that react to the pick. */
  readonly selected = output<MedicationConceptLookup | null>();

  protected readonly suggestions = signal<MedicationConceptLookup[]>([]);

  /** Look-alike advisories for the rows on screen, keyed by concept id (HIS-086). */
  protected readonly advisories = signal<Record<string, LasaAdvisory>>({});
  protected readonly value = signal<MedicationConceptLookup | null>(null);
  protected readonly disabled = signal(false);

  // eslint-disable-next-line @typescript-eslint/no-empty-function -- replaced by registerOnChange before first use
  private onChange: (value: MedicationConceptLookup | null) => void = () => {};
  // eslint-disable-next-line @typescript-eslint/no-empty-function -- replaced by registerOnTouched before first use
  private onTouched: () => void = () => {};

  writeValue(value: MedicationConceptLookup | null): void {
    this.value.set(value ?? null);
  }

  registerOnChange(fn: (value: MedicationConceptLookup | null) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  protected search(query: string): void {
    this.medicationService
      .search(query, {
        limit: 20,
        isControlled: this.isControlled(),
        therapeuticClassItemId: this.therapeuticClassItemId(),
        includeInactive: this.includeInactive(),
      })
      .subscribe({
        next: (rows) => {
          this.suggestions.set(rows);
          this.loadAdvisories(rows);
        },
        error: () => {
          this.suggestions.set([]);
          this.advisories.set({});
        },
      });
  }

  /**
   * One call for the whole page of results. A look-alike warning that arrives per row would flicker
   * in as the user reads, which is worse than not showing it.
   */
  private loadAdvisories(rows: MedicationConceptLookup[]): void {
    if (rows.length === 0) {
      this.advisories.set({});
      return;
    }

    this.highAlertService.advisories(rows.map((row) => row.id)).subscribe({
      next: (advisories) =>
        this.advisories.set(Object.fromEntries(advisories.map((advisory) => [advisory.medicationConceptId, advisory]))),
      error: () => this.advisories.set({}),
    });
  }

  protected select(value: unknown): void {
    const row = value && typeof value === 'object' ? (value as MedicationConceptLookup) : null;
    this.value.set(row);
    this.onChange(row);
    this.onTouched();
    this.selected.emit(row);
  }
}
