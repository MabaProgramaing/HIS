import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { TableModule } from 'primeng/table';
import {
  ApiClient,
  AppShellLayoutComponent,
  ButtonComponent,
  InputComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { parseCsv } from '../decision-support/knowledge-base-file.util';

interface EarlyWarningBand {
  id: string;
  parameter: string;
  minValue: number | null;
  maxValue: number | null;
  textValue: string | null;
  points: number;
  source: string;
}

const CSV_COLUMNS = ['parameter', 'min', 'max', 'text', 'points'];

/**
 * The early-warning scoring bands (NEWS2 or the national variant the hospital adopts). Same
 * discipline as growth references: the standard is LOADED from a file, never typed from memory
 * and never hardcoded. No bands means no score anywhere -- the vitals tab and the ICU board both
 * say so rather than showing a silent zero.
 */
@Component({
  selector: 'his-emr-early-warning-bands-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, 
    ReactiveFormsModule,
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    TableModule,
    EmrNavComponent,
    SectionCardComponent,
    EmptyStateComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="growth-refs">
        <header class="growth-refs__header">
          <h1>{{ 'emr.s.earlyWarningBands' | translate }}</h1>
        </header>
        <p class="growth-refs__hint">
          The scoring bands behind the early-warning score on the vitals tab and the critical-care board. Load your
          adopted standard as CSV with columns: {{ csvColumns.join(', ') }} — parameter is RespiratoryRate,
          OxygenSaturation, SystolicBloodPressure, HeartRate, TemperatureCelsius or Consciousness (which bands on the
          recorded level text instead of min/max). Nothing is built in; with no bands loaded no score is shown.
        </p>

        <his-emr-section [heading]="'emr.s.activeStandard' | translate" [count]="bands().length" [subtitle]="bands().at(0)?.source ?? null">
          @if (bands().length === 0) {
            <his-emr-empty
              [message]="'emr.s.noEarlyWarningStandardIsLoaded' | translate"
              [hint]="'emr.s.vitalsAndTheIcuBoardShowNoScoreUntilTheAdopt' | translate"
            />
          } @else {
            <p-table [value]="bands()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.parameter' | translate }}</th>
                  <th>{{ 'emr.s.band' | translate }}</th>
                  <th>{{ 'emr.s.points' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-band>
                <tr>
                  <td class="growth-refs__name">{{ band.parameter }}</td>
                  <td>
                    @if (band.textValue) {
                      = {{ band.textValue }}
                    } @else {
                      {{ band.minValue ?? '−∞' }} – {{ band.maxValue ?? '∞' }}
                    }
                  </td>
                  <td>{{ band.points }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>

        @if (canManage()) {
          <his-emr-section [heading]="'emr.s.importAStandard' | translate">
            <form [formGroup]="form" (ngSubmit)="runImport()">
              <label class="growth-refs__field" for="ews-import-file">
                {{ 'emr.s.csvFile' | translate }}
                <input id="ews-import-file" type="file" accept=".csv" (change)="onFile($event)" />
              </label>

              <gl-input [label]="'emr.s.standardEGNews2Rcp2017' | translate" formControlName="source" />

              <div class="growth-refs__actions">
                <gl-button [loading]="importing()" [disabled]="!canImport()" (pressed)="runImport()">
                  Import{{ fileName() ? ' ' + fileName() : '' }}
                </gl-button>
              </div>
            </form>

            @if (importError(); as error) {
              <p class="growth-refs__rejected">Nothing was applied — {{ error }}</p>
            }
          </his-emr-section>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class EarlyWarningBandsPage {
  private readonly apiClient = inject(ApiClient);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly csvColumns = CSV_COLUMNS;
  protected readonly bands = signal<EarlyWarningBand[]>([]);
  protected readonly importing = signal(false);
  protected readonly importError = signal<string | null>(null);
  protected readonly fileName = signal<string | null>(null);
  private fileText: string | null = null;

  protected readonly canManage = computed(() => this.permissionService.hasPermission('emr:reference-data:manage'));

  protected readonly form = this.formBuilder.nonNullable.group({
    source: ['', Validators.required],
  });

  constructor() {
    this.load();
  }

  protected onFile(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    this.fileName.set(null);
    this.fileText = null;
    this.importError.set(null);

    if (!file) {
      return;
    }

    const reader = new FileReader();
    reader.onload = () => {
      this.fileText = String(reader.result ?? '');
      this.fileName.set(file.name);
    };
    reader.readAsText(file);
  }

  protected canImport(): boolean {
    return this.form.valid && this.fileText !== null;
  }

  protected runImport(): void {
    if (!this.canImport() || this.fileText === null) {
      return;
    }

    let rows;

    try {
      rows = this.parseRows(this.fileText);
    } catch (error) {
      this.toastService.error(error instanceof Error ? error.message : 'The file could not be read.');
      return;
    }

    this.importing.set(true);
    this.importError.set(null);

    this.apiClient
      .post<number>('/emr/vital-signs/early-warning-bands/import', { source: this.form.getRawValue().source, rows }, crypto.randomUUID())
      .subscribe({
        next: (count) => {
          this.importing.set(false);
          this.toastService.success(`Standard loaded — ${count} band(s) active.`);
          this.load();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.importing.set(false);
          this.importError.set(error.error?.detail ?? 'the import failed.');
        },
      });
  }

  private parseRows(text: string): Record<string, unknown>[] {
    const parsed = parseCsv(text);

    if (parsed.length < 2) {
      throw new Error('The file has no data rows.');
    }

    const headers = parsed[0].map((header) => header.trim().toLowerCase());
    const missing = CSV_COLUMNS.filter((column) => !headers.includes(column));

    if (missing.length > 0) {
      throw new Error(`Missing columns: ${missing.join(', ')}`);
    }

    const cell = (row: string[], column: string): string => (row[headers.indexOf(column)] ?? '').trim();

    return parsed.slice(1).map((row, index) => {
      const num = (column: string): number | null => {
        const raw = cell(row, column);
        if (!raw) {
          return null;
        }
        const value = Number(raw);
        if (Number.isNaN(value)) {
          throw new Error(`Row ${index + 1}: '${raw}' in ${column} is not a number.`);
        }
        return value;
      };

      const points = num('points');

      if (points === null) {
        throw new Error(`Row ${index + 1}: points is required.`);
      }

      return {
        parameter: cell(row, 'parameter'),
        minValue: num('min'),
        maxValue: num('max'),
        textValue: cell(row, 'text') || null,
        points,
      };
    });
  }

  private load(): void {
    this.apiClient.get<EarlyWarningBand[]>('/emr/vital-signs/early-warning-bands').subscribe({
      next: (bands) => this.bands.set(bands),
      error: () => this.bands.set([]),
    });
  }
}
