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
          <h1>{{ 'emr.s.growthReferences' | translate }}</h1>
        </header>
        <p class="growth-refs__hint">
          The percentile curves behind the paediatric growth chart. Load your adopted standard as CSV with columns:
          {{ csvColumns.join(', ') }} — sex is Male or Female, measure is WeightForAge, HeightForAge,
          HeadCircumferenceForAge or BmiForAge. Nothing is built in; an unloaded series shows no curves.
        </p>

        <his-emr-section [heading]="'emr.s.loadedSeries' | translate" [count]="status().length">
          @if (status().length === 0) {
            <his-emr-empty
              [message]="'emr.s.noGrowthReferenceIsLoaded' | translate"
              [hint]="'emr.s.theGrowthChartPlotsTheChildSOwnMeasurementsO' | translate"
            />
          } @else {
            <p-table [value]="status()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.measure' | translate }}</th>
                  <th>{{ 'emr.s.sex' | translate }}</th>
                  <th>{{ 'emr.s.agePoints' | translate }}</th>
                  <th>{{ 'emr.s.source' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr>
                  <td class="growth-refs__name">{{ row.measure }}</td>
                  <td>{{ row.sex }}</td>
                  <td>{{ row.rowCount }}</td>
                  <td>{{ row.source }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>

        @if (canManage()) {
          <his-emr-section [heading]="'emr.s.importAStandard' | translate">
            <form [formGroup]="form" (ngSubmit)="runImport()">
              <label class="growth-refs__field" for="growth-import-file">
                {{ 'emr.s.csvFile' | translate }}
                <input id="growth-import-file" type="file" accept=".csv" (change)="onFile($event)" />
              </label>

              <gl-input [label]="'emr.s.standardEGWhoChildGrowthStandards2006' | translate" formControlName="source" />

              <div class="growth-refs__actions">
                <gl-button [loading]="importing()" [disabled]="!canImport()" (pressed)="runImport()">
                  Import{{ fileName() ? ' ' + fileName() : '' }}
                </gl-button>
              </div>
            </form>

            @if (result(); as importResult) {
              @if (importResult.applied) {
                <p class="growth-refs__meta">Loaded {{ importResult.rowCount }} reference row(s).</p>
              } @else {
                <p class="growth-refs__rejected">
                  Nothing was applied — {{ importResult.errors.length }} problem(s):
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
  private readonly formBuilder = inject(FormBuilder);

  protected readonly csvColumns = CSV_COLUMNS;
  protected readonly status = signal<GrowthReferenceStatus[]>([]);
  protected readonly importing = signal(false);
  protected readonly result = signal<GrowthImportResult | null>(null);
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
      this.toastService.error(error instanceof Error ? error.message : 'The file could not be read.');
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
            this.toastService.success('Growth reference loaded.');
            this.load();
          }
        },
        error: () => {
          this.importing.set(false);
          this.toastService.error('The import failed. Nothing was applied.');
        },
      });
  }

  private parseRows(text: string): Record<string, unknown>[] {
    const parsed = parseCsv(text);

    if (parsed.length < 2) {
      throw new Error('The file has no data rows.');
    }

    const headers = parsed[0].map((header) => header.trim());
    const missing = CSV_COLUMNS.filter(
      (column) => !headers.some((header) => header.toLowerCase() === column.toLowerCase()),
    );

    if (missing.length > 0) {
      throw new Error(`Missing columns: ${missing.join(', ')}`);
    }

    const cell = (row: string[], column: string): string => {
      const index = headers.findIndex((header) => header.toLowerCase() === column.toLowerCase());
      return (row[index] ?? '').trim();
    };

    return parsed.slice(1).map((row, index) => {
      const number = (column: string): number => {
        const value = Number(cell(row, column));
        if (Number.isNaN(value)) {
          throw new Error(`Row ${index + 1}: '${cell(row, column)}' in ${column} is not a number.`);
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
