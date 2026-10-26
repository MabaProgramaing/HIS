import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { MedicationConceptLookup } from '../medications/medication.models';
import { MedicationPickerComponent } from '../shared/medication-picker.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyReferenceService, PharmacyUnitOfMeasure } from '../shared/pharmacy-reference.service';
import { FormulaVersionStatus } from './compounding.models';
import {
  ONCOLOGY_DOSE_BASES,
  OncologyDoseBasis,
  OncologyProtocol,
  OncologyProtocolDayInput,
  OncologyProtocolVersion,
} from './oncology.models';
import { OncologyProtocolService } from './oncology.service';

interface BandRow {
  medicationConceptId: string;
  medicationName: string;
  basis: OncologyDoseBasis;
  plannedDose: number;
  minimumDose: number | null;
  maximumDose: number | null;
  doseUnitOfMeasureId: string | null;
  unitName: string | null;
}

interface DayRow {
  dayNumber: number;
  description: string | null;
  bands: BandRow[];
}

/**
 * The approved chemotherapy regimen library (spec §35; HIS-113).
 *
 * A published version is read-only here because it is read-only on the server: the way to change a
 * regimen is to draft the next version and publish it. That is what lets a course given last year
 * still say exactly what it was given under — the same rule the master formulas follow, and stated
 * the same way on purpose.
 */
@Component({
  selector: 'his-pharmacy-protocols-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    FormsModule,
    InputNumberModule,
    InputTextModule,
    MedicationPickerComponent,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TableModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="protocols">
        <header class="protocols__header">
          <div>
            <h1>{{ 'protocols.title' | translate }}</h1>
            <p class="protocols__subtitle">{{ 'protocols.subtitle' | translate }}</p>
          </div>
          @if (canAuthor()) {
            <p-button [label]="'protocols.newProtocol' | translate" icon="pi pi-plus" (onClick)="openProtocol(null)" />
          }
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <div class="protocols__filters">
          <input
            pInputText
            class="protocols__search"
            id="protocols-search"
            [ngModel]="search()"
            (ngModelChange)="search.set($event)"
            (keyup.enter)="load()"
            [placeholder]="'protocols.searchPlaceholder' | translate"
          />
          <label class="protocols__field" for="protocols-inactive">
            <p-checkbox inputId="protocols-inactive" [binary]="true" [ngModel]="includeInactive()" (ngModelChange)="onIncludeInactive($event)" />
            {{ 'protocols.includeInactive' | translate }}
          </label>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </div>

        @for (protocol of protocols(); track protocol.id) {
          <section class="protocols__card">
            <header class="protocols__row">
              <div>
                <h2>{{ protocol.code }} · {{ protocol.nameEn }}</h2>
                <p class="protocols__meta">
                  @if (protocol.tumourGroupName) {
                    {{ protocol.tumourGroupName }}
                  }
                  @if (protocol.treatmentIntentName) {
                    · {{ protocol.treatmentIntentName }}
                  }
                  @if (!protocol.isActive) {
                    · {{ 'protocols.inactive' | translate }}
                  }
                </p>
              </div>
              @if (canAuthor()) {
                <p-button [text]="true" [label]="'common.edit' | translate" (onClick)="openProtocol(protocol)" />
                <p-button [text]="true" [label]="'protocols.newVersion' | translate" (onClick)="openVersion(protocol, null)" />
              }
            </header>

            <gl-data-table
              [items]="protocol.versions"
              [columns]="versionColumns()"
              [lazy]="false"
              [rowKey]="'id'"
              [rowActions]="versionActionsFor(protocol)"
            >
              <ng-template glCell="version" let-version>
                v{{ version.version }}
                @if (version.reference) {
                  <div class="protocols__meta">{{ version.reference }}</div>
                }
              </ng-template>
              <ng-template glCell="cycle" let-version>
                {{ version.cycleLengthDays }} {{ 'protocols.dayUnit' | translate }}
                <div class="protocols__meta">
                  @if (version.numberOfCycles !== null) {
                    {{ version.numberOfCycles }} {{ 'protocols.cycles' | translate }}
                  } @else {
                    {{ 'protocols.untilProgression' | translate }}
                  }
                </div>
              </ng-template>
              <ng-template glCell="days" let-version>
                @for (day of version.days; track day.id) {
                  <div class="protocols__meta">
                    {{ 'protocols.day' | translate }} {{ day.dayNumber }}:
                    @for (band of day.bands; track band.id) {
                      {{ band.medicationName }}
                      {{ band.plannedDose }}{{ band.doseUnitCode ? ' ' + band.doseUnitCode : '' }}{{ basisSuffix(band.basis) }}
                      ({{ band.minimumDose ?? '—' }}–{{ band.maximumDose ?? '—' }})
                    }
                  </div>
                }
              </ng-template>
              <ng-template glCell="status" let-version>
                <p-tag [severity]="statusTone(version.status)" [value]="'compounding.versionStatuses.' + version.status | translate" />
                @if (version.publishedByName) {
                  <div class="protocols__meta">{{ version.publishedByName }}</div>
                }
              </ng-template>
            </gl-data-table>
          </section>
        } @empty {
          <p class="protocols__empty">{{ 'protocols.none' | translate }}</p>
        }
      </div>

      <p-dialog
        [visible]="protocolVisible()"
        (visibleChange)="$event ? null : protocolVisible.set(false)"
        [modal]="true"
        [style]="{ width: '34rem' }"
        [header]="'protocols.protocol' | translate"
      >
        <div class="protocols__form">
          <label class="protocols__field" for="protocol-code">
            {{ 'protocols.code' | translate }} <span aria-hidden="true">*</span>
            <input pInputText id="protocol-code" [ngModel]="formCode()" (ngModelChange)="formCode.set($event)" [disabled]="editingProtocolId() !== null" />
          </label>
          <label class="protocols__field" for="protocol-name-en">
            {{ 'compounding.nameEn' | translate }} <span aria-hidden="true">*</span>
            <input pInputText id="protocol-name-en" [ngModel]="formNameEn()" (ngModelChange)="formNameEn.set($event)" />
          </label>
          <label class="protocols__field" for="protocol-name-ar">
            {{ 'compounding.nameAr' | translate }}
            <input pInputText id="protocol-name-ar" [ngModel]="formNameAr()" (ngModelChange)="formNameAr.set($event)" />
          </label>

          @if (dialogError(); as message) {
            <p-message severity="error" [closable]="false">{{ message }}</p-message>
          }

          <div class="protocols__actions">
            <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="protocolVisible.set(false)" />
            <p-button [label]="'common.save' | translate" [disabled]="!formCode() || !formNameEn()" (onClick)="saveProtocol()" />
          </div>
        </div>
      </p-dialog>

      <p-dialog
        [visible]="versionVisible()"
        (visibleChange)="$event ? null : versionVisible.set(false)"
        [modal]="true"
        [style]="{ width: '52rem' }"
        [header]="'protocols.version' | translate"
      >
        <div class="protocols__form">
          <p-message severity="info" [closable]="false">{{ 'protocols.versionHint' | translate }}</p-message>

          <div class="protocols__row">
            <label class="protocols__field" for="version-cycle-length">
              {{ 'protocols.cycleLength' | translate }} <span aria-hidden="true">*</span>
              <p-inputnumber inputId="version-cycle-length" [ngModel]="formCycleLength()" (ngModelChange)="formCycleLength.set($event)" [min]="1" [max]="365" />
            </label>
            <label class="protocols__field" for="version-cycles">
              {{ 'protocols.numberOfCycles' | translate }}
              <p-inputnumber inputId="version-cycles" [ngModel]="formCycles()" (ngModelChange)="formCycles.set($event)" [min]="1" />
            </label>
          </div>
          <p class="protocols__hint">{{ 'protocols.numberOfCyclesHint' | translate }}</p>

          <label class="protocols__field" for="version-reference">
            {{ 'protocols.reference' | translate }}
            <input pInputText id="version-reference" [ngModel]="formReference()" (ngModelChange)="formReference.set($event)" />
          </label>

          <label class="protocols__field" for="version-notes">
            {{ 'common.notes' | translate }}
            <textarea pTextarea id="version-notes" rows="2" [ngModel]="formNotes()" (ngModelChange)="formNotes.set($event)"></textarea>
          </label>

          <h3>{{ 'protocols.bands' | translate }}</h3>

          <div class="protocols__row">
            <label class="protocols__field" for="band-day">
              {{ 'protocols.day' | translate }}
              <p-inputnumber inputId="band-day" [ngModel]="bandDay()" (ngModelChange)="bandDay.set($event)" [min]="1" />
            </label>
            <his-pharmacy-medication-picker
              [placeholder]="'protocols.selectMedication' | translate"
              [ngModel]="bandConcept()"
              (ngModelChange)="bandConcept.set($event)"
            />
            <label class="protocols__field" for="band-basis">
              {{ 'protocols.basis' | translate }}
              <p-select
                inputId="band-basis"
                [options]="bases"
                [ngModel]="bandBasis()"
                (ngModelChange)="bandBasis.set($event)"
                [optionLabel]="'label'"
                optionValue="value"
              />
            </label>
            <label class="protocols__field" for="band-planned">
              {{ 'protocols.planned' | translate }}
              <p-inputnumber inputId="band-planned" [ngModel]="bandPlanned()" (ngModelChange)="bandPlanned.set($event)" [min]="0" [maxFractionDigits]="4" />
            </label>
            <label class="protocols__field" for="band-min">
              {{ 'protocols.minimum' | translate }}
              <p-inputnumber inputId="band-min" [ngModel]="bandMinimum()" (ngModelChange)="bandMinimum.set($event)" [min]="0" [maxFractionDigits]="4" />
            </label>
            <label class="protocols__field" for="band-max">
              {{ 'protocols.maximum' | translate }}
              <p-inputnumber inputId="band-max" [ngModel]="bandMaximum()" (ngModelChange)="bandMaximum.set($event)" [min]="0" [maxFractionDigits]="4" />
            </label>
            <label class="protocols__field" for="band-unit">
              {{ 'protocols.unit' | translate }}
              <p-select
                inputId="band-unit"
                [options]="units()"
                [ngModel]="bandUnitId()"
                (ngModelChange)="bandUnitId.set($event)"
                optionLabel="code"
                optionValue="id"
                [showClear]="true"
              />
            </label>
            <p-button [label]="'protocols.addBand' | translate" [disabled]="!canAddBand()" (onClick)="addBand()" />
          </div>

          <p-table [value]="dayRows()" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'protocols.day' | translate }}</th>
                <th>{{ 'products.medication' | translate }}</th>
                <th>{{ 'protocols.basis' | translate }}</th>
                <th class="protocols__num">{{ 'protocols.planned' | translate }}</th>
                <th class="protocols__num">{{ 'protocols.band' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>{{ row.dayNumber }}</td>
                <td>{{ row.band.medicationName }}</td>
                <td>{{ 'protocols.bases.' + row.band.basis | translate }}</td>
                <td class="protocols__num">{{ row.band.plannedDose }} {{ row.band.unitName ?? '' }}</td>
                <td class="protocols__num">{{ row.band.minimumDose ?? '—' }}–{{ row.band.maximumDose ?? '—' }}</td>
                <td>
                  <p-button icon="pi pi-times" [text]="true" severity="danger" [ariaLabel]="'common.remove' | translate" (onClick)="removeBand(row.dayNumber, row.band.medicationConceptId)" />
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6" class="protocols__empty">{{ 'protocols.noBands' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>

          @if (dialogError(); as message) {
            <p-message severity="error" [closable]="false">{{ message }}</p-message>
          }

          <div class="protocols__actions">
            <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="versionVisible.set(false)" />
            <p-button [label]="'common.save' | translate" [disabled]="days().length === 0" (onClick)="saveVersion()" />
          </div>
        </div>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './protocols.page.scss',
})
export class OncologyProtocolsPage {
  private readonly protocolService = inject(OncologyProtocolService);
  private readonly referenceService = inject(PharmacyReferenceService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly protocols = signal<OncologyProtocol[]>([]);
  protected readonly units = signal<PharmacyUnitOfMeasure[]>([]);
  protected readonly search = signal('');
  protected readonly includeInactive = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);

  protected readonly protocolVisible = signal(false);
  protected readonly editingProtocolId = signal<string | null>(null);
  protected readonly formCode = signal('');
  protected readonly formNameEn = signal('');
  protected readonly formNameAr = signal('');

  protected readonly versionVisible = signal(false);
  protected readonly versionProtocolId = signal<string | null>(null);
  protected readonly editingVersionId = signal<string | null>(null);
  protected readonly formCycleLength = signal<number>(21);
  protected readonly formCycles = signal<number | null>(null);
  protected readonly formReference = signal('');
  protected readonly formNotes = signal('');
  protected readonly days = signal<DayRow[]>([]);

  protected readonly bandDay = signal<number>(1);
  protected readonly bandConcept = signal<MedicationConceptLookup | null>(null);
  protected readonly bandBasis = signal<OncologyDoseBasis>('PerSquareMetre');
  protected readonly bandPlanned = signal<number | null>(null);
  protected readonly bandMinimum = signal<number | null>(null);
  protected readonly bandMaximum = signal<number | null>(null);
  protected readonly bandUnitId = signal<string | null>(null);

  protected readonly bases = ONCOLOGY_DOSE_BASES.map((value) => ({
    value,
    label: this.translate.instant('protocols.bases.' + value),
  }));

  protected readonly canAuthor = computed(() => this.permissionService.hasPermission('pharmacy:oncology-protocols:author'));

  protected readonly canPublish = computed(() => this.permissionService.hasPermission('pharmacy:oncology-protocols:publish'));

  /** Flattened for the table: one row per band, carrying the day it belongs to. */
  protected readonly dayRows = computed(() =>
    this.days().flatMap((day) => day.bands.map((band) => ({ dayNumber: day.dayNumber, band }))),
  );

  protected readonly versionColumns = computed<DataTableColumn<OncologyProtocolVersion>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'version', header: this.translate.instant('protocols.version'), alwaysVisible: true },
      { key: 'cycle', header: this.translate.instant('protocols.cycle') },
      { key: 'days', header: this.translate.instant('protocols.days') },
      { key: 'status', header: this.translate.instant('common.status') },
    ];
  });

  /** Each card's actions close over that card's own protocol, since a version by itself does not carry it. */
  protected versionActionsFor(protocol: OncologyProtocol): DataTableRowAction<OncologyProtocolVersion>[] {
    return [
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('common.edit'),
        visible: (version) => version.status === 'Draft' && this.canAuthor(),
        onClick: (version) => this.openVersion(protocol, version),
      },
      {
        icon: 'pi pi-check',
        label: this.translate.instant('protocols.publish'),
        visible: (version) => version.status === 'Draft' && this.canPublish(),
        onClick: (version) => this.publish(version),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('protocols.retire'),
        severity: 'danger',
        visible: (version) => version.status === 'Published' && this.canPublish(),
        onClick: (version) => this.retire(version),
      },
    ];
  }

  constructor() {
    this.load();
    this.referenceService.unitsOfMeasure(null, 200).subscribe({ next: (units) => this.units.set(units) });
  }

  protected statusTone(status: FormulaVersionStatus): 'success' | 'warn' | 'secondary' {
    if (status === 'Published') {
      return 'success';
    }

    return status === 'Draft' ? 'warn' : 'secondary';
  }

  protected basisSuffix(basis: OncologyDoseBasis): string {
    switch (basis) {
      case 'PerSquareMetre':
        return '/m²';
      case 'PerKilogram':
        return '/kg';
      case 'AreaUnderCurve':
        return ' AUC';
      default:
        return '';
    }
  }

  protected onIncludeInactive(value: boolean): void {
    this.includeInactive.set(value);
    this.load();
  }

  protected load(): void {
    this.error.set(null);

    this.protocolService.protocols({ includeInactive: this.includeInactive(), search: this.search() || null }).subscribe({
      next: (protocols) => this.protocols.set(protocols),
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('protocols.loadError')),
    });
  }

  protected openProtocol(protocol: OncologyProtocol | null): void {
    this.dialogError.set(null);
    this.editingProtocolId.set(protocol?.id ?? null);
    this.formCode.set(protocol?.code ?? '');
    this.formNameEn.set(protocol?.nameEn ?? '');
    this.formNameAr.set(protocol?.nameAr ?? '');
    this.protocolVisible.set(true);
  }

  protected saveProtocol(): void {
    this.dialogError.set(null);

    this.protocolService
      .saveProtocol({
        id: this.editingProtocolId(),
        code: this.formCode(),
        nameEn: this.formNameEn(),
        nameAr: this.formNameAr() || null,
        tumourGroupItemId: null,
        treatmentIntentItemId: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('protocols.savedToast'));
          this.protocolVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) => this.dialogError.set(error?.message || this.translate.instant('protocols.saveError')),
      });
  }

  protected openVersion(protocol: OncologyProtocol, version: OncologyProtocolVersion | null): void {
    this.dialogError.set(null);
    this.versionProtocolId.set(protocol.id);
    this.editingVersionId.set(version?.id ?? null);
    this.formCycleLength.set(version?.cycleLengthDays ?? 21);
    this.formCycles.set(version?.numberOfCycles ?? null);
    this.formReference.set(version?.reference ?? '');
    this.formNotes.set(version?.notes ?? '');

    this.days.set(
      (version?.days ?? []).map((day) => ({
        dayNumber: day.dayNumber,
        description: day.description,
        bands: day.bands.map((band) => ({
          medicationConceptId: band.medicationConceptId,
          medicationName: band.medicationName,
          basis: band.basis,
          plannedDose: band.plannedDose,
          minimumDose: band.minimumDose,
          maximumDose: band.maximumDose,
          doseUnitOfMeasureId: band.doseUnitOfMeasureId,
          unitName: band.doseUnitCode,
        })),
      })),
    );

    this.versionVisible.set(true);
  }

  protected canAddBand(): boolean {
    return this.bandConcept() !== null && (this.bandPlanned() ?? 0) > 0 && (this.bandDay() ?? 0) >= 1;
  }

  protected addBand(): void {
    const concept = this.bandConcept();
    const planned = this.bandPlanned();
    const dayNumber = this.bandDay();

    if (!concept || planned === null) {
      return;
    }

    const unit = this.units().find((u) => u.id === this.bandUnitId()) ?? null;

    const band: BandRow = {
      medicationConceptId: concept.id,
      medicationName: concept.genericNameEn,
      basis: this.bandBasis(),
      plannedDose: planned,
      minimumDose: this.bandMinimum(),
      maximumDose: this.bandMaximum(),
      doseUnitOfMeasureId: unit?.id ?? null,
      unitName: unit?.code ?? null,
    };

    const days = [...this.days()];
    const existing = days.find((d) => d.dayNumber === dayNumber);

    if (existing) {
      // One band per drug per day, the same rule the server enforces: two ranges for the same
      // cytotoxic on the same day is how a check passes against the wrong one.
      existing.bands = [...existing.bands.filter((b) => b.medicationConceptId !== band.medicationConceptId), band];
    } else {
      days.push({ dayNumber, description: null, bands: [band] });
    }

    this.days.set(days.sort((a, b) => a.dayNumber - b.dayNumber));
    this.bandConcept.set(null);
    this.bandPlanned.set(null);
    this.bandMinimum.set(null);
    this.bandMaximum.set(null);
  }

  protected removeBand(dayNumber: number, medicationConceptId: string): void {
    const days = this.days()
      .map((day) =>
        day.dayNumber === dayNumber
          ? { ...day, bands: day.bands.filter((b) => b.medicationConceptId !== medicationConceptId) }
          : day,
      )
      .filter((day) => day.bands.length > 0);

    this.days.set(days);
  }

  protected saveVersion(): void {
    const protocolId = this.versionProtocolId();

    if (!protocolId) {
      return;
    }

    this.dialogError.set(null);

    const days: OncologyProtocolDayInput[] = this.days().map((day) => ({
      dayNumber: day.dayNumber,
      description: day.description,
      bands: day.bands.map((band) => ({
        medicationConceptId: band.medicationConceptId,
        basis: band.basis,
        plannedDose: band.plannedDose,
        minimumDose: band.minimumDose,
        maximumDose: band.maximumDose,
        doseUnitOfMeasureId: band.doseUnitOfMeasureId,
        routeItemId: null,
      })),
    }));

    this.protocolService
      .saveVersion(protocolId, {
        versionId: this.editingVersionId(),
        cycleLengthDays: this.formCycleLength(),
        numberOfCycles: this.formCycles(),
        reference: this.formReference() || null,
        notes: this.formNotes() || null,
        days,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('protocols.savedToast'));
          this.versionVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) => this.dialogError.set(error?.message || this.translate.instant('protocols.saveError')),
      });
  }

  protected publish(version: OncologyProtocolVersion): void {
    this.protocolService.publishVersion(version.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('protocols.publishedToast'));
        this.load();
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('protocols.saveError')),
    });
  }

  protected retire(version: OncologyProtocolVersion): void {
    this.protocolService.retireVersion(version.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('protocols.retiredToast'));
        this.load();
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('protocols.saveError')),
    });
  }
}
