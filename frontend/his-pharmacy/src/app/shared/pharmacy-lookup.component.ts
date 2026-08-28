import { ChangeDetectionStrategy, Component, effect, inject, input, model, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { PharmacyLookupCatalog, PharmacyLookupItem, PharmacyReferenceService } from './pharmacy-reference.service';

/**
 * THE pharmacy reference autocomplete (structured-data policy; spec §7). Searches a controlled
 * catalog server-side -- code, English and Arabic names and synonyms all match -- with
 * `forceSelection` so what the form submits is always a real reference id. Free typing never
 * becomes data: a medication's dose form, route, storage condition or controlled category is picked
 * here or it is not set at all.
 */
@Component({
  selector: 'his-pharmacy-lookup',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AutoCompleteModule, FormsModule],
  template: `
    <label class="pharmacy-lookup" [for]="inputId()">
      <span class="pharmacy-lookup__label">
        {{ label() }}@if (required()) {<span aria-hidden="true"> *</span>}
      </span>
      <p-autocomplete
        [inputId]="inputId()"
        [ngModel]="selected()"
        (ngModelChange)="onModelChange($event)"
        [suggestions]="suggestions()"
        (completeMethod)="search($event)"
        [forceSelection]="true"
        [delay]="250"
        [placeholder]="placeholder()"
        [showClear]="true"
        [disabled]="disabled()"
        fluid
        optionLabel="nameEn"
      >
        <ng-template let-item #item>
          <div class="pharmacy-lookup__option">
            <span>
              {{ item.nameEn }}
              @if (item.nameAr) {
                <span class="pharmacy-lookup__name-ar"> · {{ item.nameAr }}</span>
              }
            </span>
            <span class="pharmacy-lookup__meta">{{ item.code }}</span>
          </div>
        </ng-template>
      </p-autocomplete>
    </label>
  `,
  styles: `
    .pharmacy-lookup {
      display: flex;
      flex-direction: column;
      gap: var(--gl-space-1);
      font-size: var(--gl-font-size-sm);
    }

    .pharmacy-lookup__option {
      display: flex;
      flex-direction: column;
    }

    .pharmacy-lookup__name-ar,
    .pharmacy-lookup__meta {
      color: var(--gl-color-text-muted);
      font-size: var(--gl-font-size-xs, 0.75rem);
    }
  `,
})
export class PharmacyLookupComponent {
  private readonly referenceService = inject(PharmacyReferenceService);

  readonly catalog = input.required<PharmacyLookupCatalog>();
  readonly label = input.required<string>();
  readonly placeholder = input('');
  readonly required = input(false);
  readonly disabled = input(false);
  readonly inputId = input(`pharmacy-lookup-${Math.random().toString(36).slice(2, 9)}`);

  /** Two-way bound so a parent form can preset the value when editing an existing record. */
  readonly selected = model<PharmacyLookupItem | null>(null);

  readonly selectedIdChange = output<string | null>();

  protected readonly suggestions = signal<PharmacyLookupItem[]>([]);

  constructor() {
    effect(() => this.selectedIdChange.emit(this.selected()?.id ?? null));
  }

  protected search(event: AutoCompleteCompleteEvent): void {
    this.referenceService.lookup(this.catalog(), event.query).subscribe({
      next: (items) => this.suggestions.set(items),
      error: () => this.suggestions.set([]),
    });
  }

  protected onModelChange(value: PharmacyLookupItem | string | null): void {
    // forceSelection still streams keystrokes through ngModel; only a real selection counts.
    this.selected.set(typeof value === 'string' ? null : value);
  }
}
