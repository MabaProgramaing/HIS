import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import {
  ApiClient,
  AppShellLayoutComponent,
  ButtonComponent,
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
import { enumLabel } from '../shared/enum-label';

interface GrowthReferenceStatus {
  sex: string;
  measure: string;
  rowCount: number;
  source: string;
}

interface GrowthImportResult {
  applied: boolean;
  rowCount: number;
  errors: string[];
}

const CSV_COLUMNS = ['sex', 'measure', 'ageMonths', 'p3', 'p15', 'p50', 'p85', 'p97'];

/**
 * Growth reference administration (spec §46). The percentile curves are the standard the hospital
 * adopts -- WHO or national -- loaded from a file, never typed from memory and never hardcoded. A
 * file that fails validation applies nothing: half a growth standard misclassifies half the ward.
 * Re-importing a series supersedes the previous load for exactly that series.
 */
@Component({
  selector: 'his-emr-growth-references-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe,
    DynamicFormComponent,
    AppShellLayoutComponent,
    ButtonComponent,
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
          <h1>{{ 'emr.s.growthReferences' | translate }}</h1>
        </header>
        <p class="growth-refs__hint">
          {{ 'emr.s.growthReferencesHint' | translate: { columns: csvColumns.join(', ') } }}
        </p>

        <his-emr-section [heading]="'emr.s.loadedSeries' | translate" [count]="status().length">
          @if (status().length === 0) {
            <his-emr-empty
              [message]="'emr.s.noGrowthReferenceIsLoaded' | translate"
              [hint]="'emr.s.theGrowthChartPlotsTheChildSOwnMeasurementsO' | translate"
            />
          } @else {
            <gl-data-table [items]="status()" [columns]="columns()" [lazy]="false" />
          }
        </his-emr-section>

        @if (canManage()) {
          <his-emr-section [heading]="'emr.s.importAStandard' | translate">
            <form (ngSubmit)="runImport()">
              <label class="growth-refs__field" for="growth-import-file">
                {{ 'emr.s.csvFile' | translate }}
                <input id="growth-import-file" type="file" accept=".csv" (change)="onFile($event)" />
              </label>

              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

              <div class="growth-refs__actions">
                <gl-button [loading]="importing()" [disabled]="!canImport()" (pressed)="runImport()">
                  {{ fileName() ? ('emr.s.importFile' | translate: { file: fileName() }) : ('emr.s.import' | translate) }}
                </gl-button>
              </div>
            </form>

            @if (result(); as importResult) {
              @if (importResult.applied) {
                <p class="growth-refs__meta">{{ 'emr.s.loadedReferenceRowsCount' | translate: { count: importResult.rowCount } }}</p>
              } @else {
                <p class="growth-refs__rejected">
                  {{ 'emr.s.nothingAppliedProblemsCount' | translate: { count: importResult.errors.length } }}
                </p>
                <ul class="growth-refs__errors">
                  @for (error of importResult.errors; track $index) {
                    <li>{{ error }}</li>
                  }
                </ul>
              }
            }
          </his-emr-section>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class GrowthReferencesPage {
  private readonly apiClient = inject(ApiClient);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

  protected readonly csvColumns = CSV_COLUMNS;
  protected readonly status = signal<GrowthReferenceStatus[]>([]);
  protected readonly importing = signal(false);
  protected readonly result = signal<GrowthImportResult | null>(null);
  protected readonly fileName = signal<string | null>(null);
  private fileText: string | null = null;

  protected readonly canManage = computed(() => this.permissionService.hasPermission('emr:reference-data:manage'));

  protected readonly columns = computed<DataTableColumn<GrowthReferenceStatus>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'measure', header: this.translate.instant('emr.s.measure'), alwaysVisible: true, cell: (row) => row.measure },
      { key: 'sex', header: this.translate.instant('emr.s.sex'), cell: (row) => enumLabel(this.translate, row.sex) },
      { key: 'agePoints', header: this.translate.instant('emr.s.agePoints'), cell: (row) => `${row.rowCount}` },
      { key: 'source', header: this.translate.instant('emr.s.source'), cell: (row) => row.source },
    ];
  });

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [{ key: 'source', fieldType: 'text', required: true }];

  protected readonly form = buildFormGroup({ id: 'growth-reference-import', fields: GrowthReferencesPage.FORM_FIELDS }, {});
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'growth-reference-import',
      fields: [{ ...GrowthReferencesPage.FORM_FIELDS[0], label: this.translate.instant('emr.s.standardEGWhoChildGrowthStandards2006') }],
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
    this.result.set(null);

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
      this.toastService.error(error instanceof Error ? error.message : this.translate.instant('emr.s.theFileCouldNotBeRead'));
      return;
    }

    this.importing.set(true);

    this.apiClient
      .post<GrowthImportResult>('/emr/reference/growth-references/import', {
        source: this.form.getRawValue().source,
        rows,
      }, crypto.randomUUID())
      .subscribe({
        next: (result) => {
          this.importing.set(false);
          this.result.set(result);

          if (result.applied) {
            this.toastService.success(this.translate.instant('emr.s.growthReferenceLoaded'));
            this.load();
          }
        },
        error: () => {
          this.importing.set(false);
          this.toastService.error(this.translate.instant('emr.s.importFailedNothingApplied'));
        },
      });
  }

  private parseRows(text: string): Record<string, unknown>[] {
    const parsed = parseCsv(text);

    if (parsed.length < 2) {
      throw new Error(this.translate.instant('emr.s.fileHasNoDataRows'));
    }

    const headers = parsed[0].map((header) => header.trim());
    const missing = CSV_COLUMNS.filter(
      (column) => !headers.some((header) => header.toLowerCase() === column.toLowerCase()),
    );

    if (missing.length > 0) {
      throw new Error(this.translate.instant('emr.s.missingColumnsList', { columns: missing.join(', ') }));
    }

    const cell = (row: string[], column: string): string => {
      const index = headers.findIndex((header) => header.toLowerCase() === column.toLowerCase());
      return (row[index] ?? '').trim();
    };

    return parsed.slice(1).map((row, index) => {
      const number = (column: string): number => {
        const value = Number(cell(row, column));
        if (Number.isNaN(value)) {
          throw new Error(
            this.translate.instant('emr.s.csvRowValueNotANumber', { row: index + 1, value: cell(row, column), column }),
          );
        }
        return value;
      };

      return {
        sex: cell(row, 'sex'),
        measure: cell(row, 'measure'),
        ageMonths: number('ageMonths'),
        p3: number('p3'),
        p15: number('p15'),
        p50: number('p50'),
        p85: number('p85'),
        p97: number('p97'),
      };
    });
  }

  private load(): void {
    this.apiClient.get<GrowthReferenceStatus[]>('/emr/reference/growth-references/status').subscribe({
      next: (status) => this.status.set(status),
      error: () => this.status.set([]),
    });
  }
}
