import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import {
  ApiClient,
  AppShellLayoutComponent,
  ButtonComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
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
    DynamicFormComponent,
    AppShellLayoutComponent,
    ButtonComponent,
    DataTableCellDirective,
    DataTableComponent,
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
          {{ 'emr.s.earlyWarningBandsHint' | translate: { columns: csvColumns.join(', ') } }}
        </p>

        <his-emr-section [heading]="'emr.s.activeStandard' | translate" [count]="bands().length" [subtitle]="bands().at(0)?.source ?? null">
          @if (bands().length === 0) {
            <his-emr-empty
              [message]="'emr.s.noEarlyWarningStandardIsLoaded' | translate"
              [hint]="'emr.s.vitalsAndTheIcuBoardShowNoScoreUntilTheAdopt' | translate"
            />
          } @else {
            <gl-data-table [items]="bands()" [columns]="columns()" [lazy]="false" [rowKey]="'id'">
              <ng-template glCell="band" let-band>
                @if (band.textValue) {
                  = {{ band.textValue }}
                } @else {
                  {{ band.minValue ?? '−∞' }} – {{ band.maxValue ?? '∞' }}
                }
              </ng-template>
            </gl-data-table>
          }
        </his-emr-section>

        @if (canManage()) {
          <his-emr-section [heading]="'emr.s.importAStandard' | translate">
            <form (ngSubmit)="runImport()">
              <label class="growth-refs__field" for="ews-import-file">
                {{ 'emr.s.csvFile' | translate }}
                <input id="ews-import-file" type="file" accept=".csv" (change)="onFile($event)" />
              </label>

              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="growth-refs__actions">
                <gl-button [loading]="importing()" [disabled]="!canImport()" (pressed)="runImport()">
                  {{ 'emr.s.import' | translate }}{{ fileName() ? ' ' + fileName() : '' }}
                </gl-button>
              </div>
            </form>

            @if (importError(); as error) {
              <p class="growth-refs__rejected">{{ 'emr.s.nothingWasApplied' | translate: { error: error } }}</p>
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
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);

  protected readonly csvColumns = CSV_COLUMNS;
  protected readonly bands = signal<EarlyWarningBand[]>([]);
  protected readonly importing = signal(false);
  protected readonly importError = signal<string | null>(null);
  protected readonly fileName = signal<string | null>(null);
  private fileText: string | null = null;

  protected readonly canManage = computed(() => this.permissionService.hasPermission('emr:reference-data:manage'));

  protected readonly columns = computed<DataTableColumn<EarlyWarningBand>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'parameter', header: this.translate.instant('emr.s.parameter'), alwaysVisible: true, cell: (row) => row.parameter },
      { key: 'band', header: this.translate.instant('emr.s.band'), exportable: false },
      { key: 'points', header: this.translate.instant('emr.s.points'), cell: (row) => `${row.points}` },
    ];
  });

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [{ key: 'source', fieldType: 'text', required: true }];

  protected readonly form = buildFormGroup({ id: 'early-warning-band-import', fields: EarlyWarningBandsPage.FORM_FIELDS }, {});
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'early-warning-band-import',
      fields: [{ ...EarlyWarningBandsPage.FORM_FIELDS[0], label: this.translate.instant('emr.s.standardEGNews2Rcp2017') }],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
      this.toastService.error(error instanceof Error ? error.message : this.translate.instant('emr.s.fileCouldNotBeRead'));
      return;
    }

    this.importing.set(true);
    this.importError.set(null);

    this.apiClient
      .post<number>('/emr/vital-signs/early-warning-bands/import', { source: this.form.getRawValue().source, rows }, crypto.randomUUID())
      .subscribe({
        next: (count) => {
          this.importing.set(false);
          this.toastService.success(this.translate.instant('emr.s.standardLoadedBands', { count }));
          this.load();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.importing.set(false);
          this.importError.set(error.error?.detail ?? this.translate.instant('emr.s.importFailedLower'));
        },
      });
  }

  private parseRows(text: string): Record<string, unknown>[] {
    const parsed = parseCsv(text);

    if (parsed.length < 2) {
      throw new Error(this.translate.instant('emr.s.fileHasNoDataRows'));
    }

    const headers = parsed[0].map((header) => header.trim().toLowerCase());
    const missing = CSV_COLUMNS.filter((column) => !headers.includes(column));

    if (missing.length > 0) {
      throw new Error(this.translate.instant('emr.s.missingColumns', { columns: missing.join(', ') }));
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
          throw new Error(this.translate.instant('emr.s.csvRowNotANumber', { row: index + 1, value: raw, column }));
        }
        return value;
      };

      const points = num('points');

      if (points === null) {
        throw new Error(this.translate.instant('emr.s.csvRowPointsRequired', { row: index + 1 }));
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
