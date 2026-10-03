import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { LanguageService } from '@greenland/his-shared';
import { AvailableBed } from './adt.models';
import { AdtService } from './adt.service';

/**
 * Where in the hospital the patient will lie: a ward, then a free bed in it ("Room 3 · Bed B").
 * Both lists come from the bed master data; only beds that are active and available are offered, so
 * the choice can never collide with an occupied or out-of-service bed.
 */
@Component({
  selector: 'his-emr-bed-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, SelectModule, TranslatePipe],
  template: `
    <div class="bed-picker">
      <label class="bed-picker__field" [attr.for]="idPrefix() + '-ward'">
        <span class="bed-picker__label">{{ 'emr.s.ward' | translate }} *</span>
        <p-select
          [inputId]="idPrefix() + '-ward'"
          [options]="wardOptions()"
          optionLabel="label"
          optionValue="value"
          [ngModel]="wardId()"
          (ngModelChange)="selectWard($event)"
          [placeholder]="(loading() ? 'emr.s.loading' : 'emr.s.selectWard') | translate"
          [emptyMessage]="'emr.s.noFreeBeds' | translate"
          appendTo="body"
          fluid
        />
      </label>

      <label class="bed-picker__field" [attr.for]="idPrefix() + '-bed'">
        <span class="bed-picker__label">{{ 'emr.s.bed' | translate }} *</span>
        <p-select
          [inputId]="idPrefix() + '-bed'"
          [options]="bedOptions()"
          optionLabel="label"
          optionValue="value"
          [ngModel]="bedId()"
          (ngModelChange)="selectBed($event)"
          [disabled]="!wardId()"
          [placeholder]="'emr.s.selectAnAvailableBed' | translate"
          appendTo="body"
          fluid
        />
      </label>

      @if (!loading() && beds().length === 0) {
        <p class="bed-picker__empty" role="status">{{ 'emr.s.noFreeBedsHint' | translate }}</p>
      }
    </div>
  `,
  styles: `
    .bed-picker {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
      gap: 16px 24px;
    }

    .bed-picker__field {
      display: flex;
      flex-direction: column;
      gap: var(--gl-field-label-gap, 6px);
      font-size: var(--gl-field-label-size, 13px);
    }

    .bed-picker__label {
      font-weight: var(--gl-field-label-weight, 600);
    }

    .bed-picker__empty {
      grid-column: 1 / -1;
      margin: 0;
      padding: 8px 12px;
      border: 1px dashed var(--gl-color-border);
      border-radius: 5px;
      color: var(--gl-color-text-muted);
      font-size: 12px;
    }
  `,
})
export class BedPickerComponent {
  /** Keeps element ids unique when two pickers share a page. */
  readonly idPrefix = input('bed-picker');
  /** The chosen bed, or null while none is. */
  readonly bedChange = output<AvailableBed | null>();

  private readonly adtService = inject(AdtService);
  private readonly languageService = inject(LanguageService);

  protected readonly beds = signal<AvailableBed[]>([]);
  protected readonly loading = signal(true);
  protected readonly wardId = signal<string | null>(null);
  protected readonly bedId = signal<string | null>(null);

  protected readonly wardOptions = computed(() => {
    const arabic = this.languageService.language() === 'ar';
    const wards = new Map<string, { label: string; free: number }>();

    for (const bed of this.beds()) {
      const name = (arabic && bed.wardNameAr) || bed.wardNameEn;
      const entry = wards.get(bed.wardId) ?? { label: name, free: 0 };
      entry.free += 1;
      wards.set(bed.wardId, entry);
    }

    return [...wards.entries()].map(([value, ward]) => ({ value, label: `${ward.label} (${ward.free})` }));
  });

  protected readonly bedOptions = computed(() => {
    const room = this.languageService.language() === 'ar' ? 'غرفة' : 'Room';
    const bedWord = this.languageService.language() === 'ar' ? 'سرير' : 'Bed';

    return this.beds()
      .filter((bed) => bed.wardId === this.wardId())
      .map((bed) => ({ value: bed.bedId, label: `${room} ${bed.roomCode} · ${bedWord} ${bed.bedCode}` }));
  });

  constructor() {
    this.reload();
  }

  /** Refetches free beds -- after an admission elsewhere has taken one. */
  reload(): void {
    this.loading.set(true);
    this.adtService.listAvailableBeds().subscribe({
      next: (beds) => {
        this.beds.set(beds);
        this.loading.set(false);

        if (this.bedId() && !beds.some((bed) => bed.bedId === this.bedId())) {
          this.selectBed(null);
        }
      },
      error: () => {
        this.beds.set([]);
        this.loading.set(false);
      },
    });
  }

  protected selectWard(wardId: string | null): void {
    this.wardId.set(wardId);
    this.selectBed(null);
  }

  protected selectBed(bedId: string | null): void {
    this.bedId.set(bedId);
    this.bedChange.emit(this.beds().find((bed) => bed.bedId === bedId) ?? null);
  }
}
