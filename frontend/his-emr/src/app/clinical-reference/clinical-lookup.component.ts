import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { LanguageService } from '@greenland/his-shared';
import {
  ClinicalLookupItem,
  ClinicalLookupSource,
  ClinicalReferenceService,
} from './clinical-reference.service';

/** A lookup row with its display name in the UI language and the other spelling beside it. */
type LookupOption = ClinicalLookupItem & { label: string; secondary: string | null; source: ClinicalLookupItem };

/**
 * THE clinical autocomplete (structured-data policy §3/§42): server-side search over a reference
 * catalog or definition master — Arabic, English, code and synonyms all match — with forced
 * selection so only a real reference row can be submitted. The selected item's id is what callers
 * store; free typing never becomes data.
 */
@Component({
  selector: 'his-emr-clinical-lookup',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AutoCompleteModule, FormsModule],
  template: `
    <label class="clinical-lookup" [for]="inputId">
      <span class="clinical-lookup__label">{{ label }}@if (required) {<span class="clinical-lookup__required"> *</span>}</span>
      <p-autocomplete
        [inputId]="inputId"
        [ngModel]="selected()"
        (ngModelChange)="onModelChange($event)"
        [suggestions]="suggestions()"
        (completeMethod)="search($event)"
        [forceSelection]="true"
        [dropdown]="true"
        dropdownMode="blank"
        [completeOnFocus]="true"
        [delay]="250"
        [placeholder]="placeholder"
        [showClear]="true"
        fluid
        optionLabel="label"
        appendTo="body"
      >
        <ng-template let-item #item>
          <div class="clinical-lookup__option">
            <span class="clinical-lookup__name">
              {{ item.label }}
              @if (item.secondary) {
                <span class="clinical-lookup__name-ar"> · {{ item.secondary }}</span>
              }
            </span>
            <span class="clinical-lookup__meta">
              {{ item.code }}@if (item.detail) { · {{ item.detail }}}
            </span>
          </div>
        </ng-template>
      </p-autocomplete>
    </label>
  `,
})
export class ClinicalLookupComponent {
  private readonly referenceService = inject(ClinicalReferenceService);
  private readonly languageService = inject(LanguageService);

  @Input({ required: true }) source!: ClinicalLookupSource;
  @Input({ required: true }) label = '';
  @Input() placeholder = 'Type to search…';
  @Input() required = false;
  @Input() inputId = `clinical-lookup-${Math.random().toString(36).slice(2, 9)}`;

  protected readonly selected = signal<LookupOption | null>(null);
  protected readonly suggestions = signal<LookupOption[]>([]);

  @Output() readonly itemChange = new EventEmitter<ClinicalLookupItem | null>();

  /** Programmatic reset/preset from the parent (e.g. after a form submit). */
  @Input()
  set item(value: ClinicalLookupItem | null) {
    this.selected.set(value ? this.toOption(value) : null);
  }

  protected search(event: AutoCompleteCompleteEvent): void {
    this.referenceService.lookup(this.source, event.query).subscribe({
      next: (items) => this.suggestions.set(items.map((item) => this.toOption(item))),
      error: () => this.suggestions.set([]),
    });
  }

  protected onModelChange(value: LookupOption | string | null): void {
    // forceSelection still streams keystrokes through ngModel; only real selections count.
    const option = typeof value === 'string' ? null : value;
    this.selected.set(option);

    // Callers get the reference row exactly as the API returned it, without display fields.
    this.itemChange.emit(option?.source ?? null);
  }

  /** Arabic first in the Arabic UI (falling back to English), English first otherwise. */
  private toOption(item: ClinicalLookupItem): LookupOption {
    const arabicName = this.languageService.language() === 'ar' ? item.nameAr : null;
    return {
      ...item,
      source: item,
      label: arabicName ?? item.nameEn,
      secondary: arabicName ? item.nameEn : item.nameAr,
    };
  }
}
