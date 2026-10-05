import { ChangeDetectionStrategy, Component, computed, inject, input, model, output, signal, effect } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import {
  INTERCHANGE_CONDITION_TYPES,
  InterchangeConditionType,
  InterchangeProtocol,
  conditionNeedsValue,
} from '../substitution/substitution.models';
import { SubstitutionService } from '../substitution/substitution.service';
import { MedicationAlternative } from './formulary.models';

interface ConditionRow {
  conditionType: InterchangeConditionType;
  numericValue: number | null;
  notes: string;
}

interface MappingRow {
  orderedDose: number | null;
  orderedUnit: PharmacyLookupItem | null;
  alternativeDose: number | null;
  alternativeUnit: PharmacyLookupItem | null;
  notes: string;
}

/**
 * The protocol on one therapeutic interchange (spec §40): the conditions it may be applied under and
 * the dose each ordered strength becomes. Saved wholesale, as the server stores it -- the conditions
 * and the mapping are one clinical statement, and a half-edited one is worse than either.
 *
 * Without a mapping or a factor the order review shows no dose at all rather than a one-for-one swap,
 * so the dialog says so instead of letting an empty protocol look finished.
 */
@Component({
  selector: 'his-pharmacy-interchange-protocol-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ButtonModule,
    DialogModule,
    FormsModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    PharmacyLookupComponent,
    SelectModule,
    TranslatePipe,
  ],
  template: `
    <p-dialog
      [visible]="visible()"
      (visibleChange)="visible.set($event)"
      [modal]="true"
      [style]="{ width: '46rem' }"
      [breakpoints]="{ '720px': '96vw' }"
      [header]="'interchange.protocolTitle' | translate"
    >
      @if (alternative(); as alt) {
        <div class="protocol">
          <p class="protocol__meta">
            <strong>{{ alt.medicationGenericName }}</strong> → <strong>{{ alt.alternativeGenericName }} {{ alt.alternativeStrength }}</strong>
          </p>

          @if (loading()) {
            <p class="protocol__meta">{{ 'common.loading' | translate }}</p>
          } @else {
            <label class="protocol__field protocol__factor" for="protocol-factor">
              <span>{{ 'interchange.factor' | translate }}</span>
              <p-inputnumber
                inputId="protocol-factor"
                [min]="0"
                [minFractionDigits]="0"
                [maxFractionDigits]="4"
                [showClear]="true"
                [ngModel]="factor()"
                (ngModelChange)="factor.set($event)"
              />
              <small class="protocol__meta">{{ 'interchange.factorHint' | translate }}</small>
            </label>

            <fieldset class="protocol__set">
              <legend>{{ 'interchange.mappings' | translate }}</legend>
              <p class="protocol__meta">{{ 'interchange.mappingsHint' | translate }}</p>
              @for (row of mappings(); track $index; let i = $index) {
                <div class="protocol__mapping">
                  <p-inputnumber [min]="0" [maxFractionDigits]="4" [ariaLabel]="'interchange.orderedDose' | translate" [placeholder]="'interchange.orderedDose' | translate" [ngModel]="row.orderedDose" (ngModelChange)="patchMapping(i, { orderedDose: $event })" />
                  <his-pharmacy-lookup catalog="dose-unit" [label]="'interchange.unit' | translate" [selected]="row.orderedUnit" (selectedChange)="patchMapping(i, { orderedUnit: $event })" />
                  <span class="protocol__arrow" aria-hidden="true">→</span>
                  <p-inputnumber [min]="0" [maxFractionDigits]="4" [ariaLabel]="'interchange.alternativeDose' | translate" [placeholder]="'interchange.alternativeDose' | translate" [ngModel]="row.alternativeDose" (ngModelChange)="patchMapping(i, { alternativeDose: $event })" />
                  <his-pharmacy-lookup catalog="dose-unit" [label]="'interchange.unit' | translate" [selected]="row.alternativeUnit" (selectedChange)="patchMapping(i, { alternativeUnit: $event })" />
                  <p-button icon="pi pi-times" [text]="true" severity="danger" [ariaLabel]="'interchange.remove' | translate" (onClick)="removeMapping(i)" />
                </div>
              }
              <p-button icon="pi pi-plus" [text]="true" size="small" [label]="'interchange.addMapping' | translate" (onClick)="addMapping()" />
            </fieldset>

            <fieldset class="protocol__set">
              <legend>{{ 'interchange.conditions' | translate }}</legend>
              <p class="protocol__meta">{{ 'interchange.conditionsHint' | translate }}</p>
              @for (row of conditions(); track $index; let i = $index) {
                <div class="protocol__condition">
                  <p-select
                    appendTo="body"
                    [options]="conditionOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [ariaLabel]="'interchange.conditionType' | translate"
                    [ngModel]="row.conditionType"
                    (ngModelChange)="patchCondition(i, { conditionType: $event, numericValue: null })"
                  />
                  @if (needsValue(row.conditionType)) {
                    <p-inputnumber [min]="0" [max]="130" [ariaLabel]="'interchange.years' | translate" [placeholder]="'interchange.years' | translate" [ngModel]="row.numericValue" (ngModelChange)="patchCondition(i, { numericValue: $event })" />
                  }
                  <p-button icon="pi pi-times" [text]="true" severity="danger" [ariaLabel]="'interchange.remove' | translate" (onClick)="removeCondition(i)" />
                </div>
              }
              <p-button icon="pi pi-plus" [text]="true" size="small" [label]="'interchange.addCondition' | translate" (onClick)="addCondition()" />
            </fieldset>

            @if (!factor() && mappings().length === 0) {
              <p-message severity="warn" [closable]="false">{{ 'interchange.noDoseWarning' | translate }}</p-message>
            }
            @if (error(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="protocol__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="visible.set(false)" />
              <p-button [label]="'common.save' | translate" [loading]="saving()" [disabled]="!isComplete() || saving()" (onClick)="save()" />
            </div>
          }
        </div>
      }
    </p-dialog>
  `,
  styles: `
    .protocol { display: flex; flex-direction: column; gap: var(--gl-space-3); }
    .protocol__meta { margin: 0; color: var(--gl-color-text-muted); font-size: var(--gl-font-size-sm); }
    .protocol__field { display: flex; flex-direction: column; gap: var(--gl-space-1); font-weight: 600; font-size: var(--gl-font-size-sm); }
    .protocol__factor { max-width: 16rem; }
    .protocol__set {
      display: flex; flex-direction: column; gap: var(--gl-space-2); margin: 0;
      padding: var(--gl-space-3); border: 1px solid var(--gl-color-border); border-radius: var(--gl-radius-lg);
      legend { padding: 0 var(--gl-space-1); font-weight: 600; }
    }
    .protocol__mapping {
      display: grid; grid-template-columns: 6rem minmax(0, 1fr) auto 6rem minmax(0, 1fr) auto; gap: var(--gl-space-2); align-items: end;
      @media (max-width: 720px) { grid-template-columns: 1fr 1fr; .protocol__arrow { display: none; } }
    }
    .protocol__arrow { padding-bottom: var(--gl-space-2); }
    .protocol__condition { display: flex; flex-wrap: wrap; gap: var(--gl-space-2); align-items: center; }
    .protocol__actions { display: flex; justify-content: flex-end; gap: var(--gl-space-2); }
  `,
})
export class InterchangeProtocolDialogComponent {
  private readonly substitution = inject(SubstitutionService);
  private readonly translate = inject(TranslateService);

  readonly visible = model(false);
  readonly alternative = input<MedicationAlternative | null>(null);
  readonly saved = output<void>();

  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly factor = signal<number | null>(null);
  protected readonly conditions = signal<ConditionRow[]>([]);
  protected readonly mappings = signal<MappingRow[]>([]);

  protected readonly needsValue = conditionNeedsValue;

  protected readonly conditionOptions = computed(() => {
    this.translate.currentLang();
    return INTERCHANGE_CONDITION_TYPES.map((value) => ({ value, label: this.translate.instant(`interchange.conditionTypes.${value}`) }));
  });

  /** Every row whole: a mapping needs both doses and both units, an age condition its years. */
  protected readonly isComplete = computed(
    () =>
      this.mappings().every((m) => !!m.orderedDose && !!m.orderedUnit && !!m.alternativeDose && !!m.alternativeUnit) &&
      this.conditions().every((c) => !conditionNeedsValue(c.conditionType) || c.numericValue !== null),
  );

  constructor() {
    // Reads the protocol each time the dialog opens on an alternative, so it never edits a stale copy.
    effect(() => {
      const alt = this.alternative();
      if (this.visible() && alt) {
        this.load(alt);
      }
    });
  }

  private load(alt: MedicationAlternative): void {
    this.loading.set(true);
    this.error.set(null);
    this.substitution.interchangeProtocols(alt.medicationConceptId).subscribe({
      next: (protocols) => {
        this.apply(protocols.find((p) => p.medicationAlternativeId === alt.id) ?? null);
        this.loading.set(false);
      },
      error: (err: { message?: string }) => {
        this.apply(null);
        this.error.set(err?.message || this.translate.instant('interchange.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  private apply(protocol: InterchangeProtocol | null): void {
    this.factor.set(protocol?.doseConversionFactor ?? null);
    this.conditions.set(
      (protocol?.conditions ?? []).map((c) => ({ conditionType: c.conditionType, numericValue: c.numericValue, notes: c.notes ?? '' })),
    );
    this.mappings.set(
      (protocol?.doseMappings ?? []).map((m) => ({
        orderedDose: m.orderedDose,
        orderedUnit: { id: m.orderedDoseUnitItemId, code: '', nameEn: m.orderedDoseUnitName ?? '', nameAr: null },
        alternativeDose: m.alternativeDose,
        alternativeUnit: { id: m.alternativeDoseUnitItemId, code: '', nameEn: m.alternativeDoseUnitName ?? '', nameAr: null },
        notes: m.notes ?? '',
      })),
    );
  }

  protected addMapping(): void {
    this.mappings.update((rows) => [...rows, { orderedDose: null, orderedUnit: null, alternativeDose: null, alternativeUnit: null, notes: '' }]);
  }

  protected patchMapping(index: number, patch: Partial<MappingRow>): void {
    this.mappings.update((rows) => rows.map((row, i) => (i === index ? { ...row, ...patch } : row)));
  }

  protected removeMapping(index: number): void {
    this.mappings.update((rows) => rows.filter((_, i) => i !== index));
  }

  protected addCondition(): void {
    this.conditions.update((rows) => [...rows, { conditionType: 'SameRouteOnly', numericValue: null, notes: '' }]);
  }

  protected patchCondition(index: number, patch: Partial<ConditionRow>): void {
    this.conditions.update((rows) => rows.map((row, i) => (i === index ? { ...row, ...patch } : row)));
  }

  protected removeCondition(index: number): void {
    this.conditions.update((rows) => rows.filter((_, i) => i !== index));
  }

  protected save(): void {
    const alt = this.alternative();
    if (!alt || !this.isComplete()) {
      return;
    }

    this.saving.set(true);
    this.error.set(null);
    this.substitution
      .saveInterchangeProtocol({
        medicationAlternativeId: alt.id,
        doseConversionFactor: this.factor() || null,
        conditions: this.conditions().map((c) => ({
          conditionType: c.conditionType,
          numericValue: conditionNeedsValue(c.conditionType) ? c.numericValue : null,
          notes: c.notes.trim() || null,
        })),
        doseMappings: this.mappings().map((m) => ({
          orderedDose: m.orderedDose ?? 0,
          orderedDoseUnitItemId: m.orderedUnit?.id ?? '',
          alternativeDose: m.alternativeDose ?? 0,
          alternativeDoseUnitItemId: m.alternativeUnit?.id ?? '',
          notes: m.notes.trim() || null,
        })),
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.visible.set(false);
          this.saved.emit();
        },
        error: (err: { message?: string }) => {
          this.saving.set(false);
          this.error.set(err?.message || this.translate.instant('interchange.saveFailed'));
        },
      });
  }
}
