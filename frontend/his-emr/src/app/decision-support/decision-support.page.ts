import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputNumberModule } from 'primeng/inputnumber';
import { TableModule } from 'primeng/table';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  InputComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { EmptyStateComponent } from '../shared/empty-state.component';
import {
  AlertSeverity,
  DecisionSupportRuleType,
  DecisionSupportRules,
  DecisionSupportService,
  ImportBatch,
  ImportPayload,
  ImportResult,
} from './decision-support.service';
import { CsvSection, csvToPayloadSection, downloadFile, exportToCsv } from './knowledge-base-file.util';

const SEVERITIES: AlertSeverity[] = ['Informational', 'Warning', 'Critical'];
const ROUTES = ['Oral', 'Intravenous', 'Intramuscular', 'Subcutaneous', 'Topical', 'Inhalation', 'Rectal', 'Other'];

/**
 * The decision-support knowledge base (spec §61, §62).
 *
 * The engine checks whatever is entered here and nothing else. That is the point: pharmacology is
 * not something the software may invent, so the rules are the hospital pharmacy's, each carrying
 * the source it came from. The coverage line at the top states plainly how much is loaded, because
 * an empty rule base produces no alerts and nobody should mistake that silence for safety.
 */
@Component({
  selector: 'his-emr-decision-support-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    SelectModule,
    InputNumberModule,
    TableModule,
    ClinicalLookupComponent,
    EmrNavComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="decision-support">
        <header class="decision-support__header">
          <h1>Decision Support Rules</h1>
        </header>

        <p class="decision-support__warning">
          The prescribing checks evaluate only the rules below. Nothing is built in. An empty rule base produces no
          alerts, and the absence of an alert is never clearance — every rule must come from your own formulary,
          monographs or pharmacy committee, and it records that source.
        </p>

        @if (rules(); as loaded) {
          <p class="decision-support__coverage">
            Loaded: {{ loaded.coverage.activeInteractionRules }} interaction rule(s),
            {{ loaded.coverage.activeCrossReactivityRules }} cross-reactivity rule(s),
            {{ loaded.coverage.activeDoseRules }} dose rule(s).
            {{ loaded.coverage.medicationsWithATherapeuticClass }} of {{ loaded.coverage.totalMedications }} medications
            have a therapeutic class, without which class-level rules cannot match them.
          </p>
        }

        <his-emr-section heading="Knowledge base files" subtitle="licensed content in, provenance out">
          <div class="decision-support__files">
            <gl-button variant="secondary" (pressed)="exportJson()">Export JSON</gl-button>
            <gl-button variant="secondary" (pressed)="exportCsv('interactions')">Interactions CSV</gl-button>
            <gl-button variant="secondary" (pressed)="exportCsv('crossReactivity')">Cross-reactivity CSV</gl-button>
            <gl-button variant="secondary" (pressed)="exportCsv('doseRules')">Dose rules CSV</gl-button>
            @if (canManage()) {
              <gl-button (pressed)="importOpen.set(!importOpen())">{{ importOpen() ? 'Cancel import' : 'Import…' }}</gl-button>
            }
          </div>

          @if (importOpen()) {
            <form [formGroup]="importForm" (ngSubmit)="runImport()">
              <label class="decision-support__field decision-support__field--wide" for="ds-import-file">
                File — the exported JSON, or one section's CSV
                <input id="ds-import-file" type="file" accept=".json,.csv" (change)="onImportFile($event)" />
              </label>

              @if (pendingCsv()) {
                <label class="decision-support__field" for="ds-import-section">
                  Which rules does this CSV carry?
                  <p-select inputId="ds-import-section" formControlName="csvSection" [options]="csvSections" />
                </label>
              }

              <label class="decision-support__field" for="ds-import-mode">
                Mode
                <p-select inputId="ds-import-mode" formControlName="mode" [options]="importModes" />
              </label>
              <p class="decision-support__meta">
                Merge adds alongside the active rules. Replace retires every active rule first — how last
                year's content is switched off when the new load arrives.
              </p>

              <gl-input label="Content source (publisher, formulary year, committee)" formControlName="source" />

              <div class="decision-support__form-actions">
                <gl-button [loading]="importing()" [disabled]="!canImport()" (pressed)="runImport()">
                  Import{{ pendingFileName() ? ' ' + pendingFileName() : '' }}
                </gl-button>
              </div>
            </form>
          }

          @if (importResult(); as result) {
            @if (result.applied) {
              <p class="decision-support__meta">
                Applied: {{ result.interactionCount }} interaction(s), {{ result.crossReactivityCount }}
                cross-reactivity rule(s), {{ result.doseRuleCount }} dose rule(s).
              </p>
            } @else {
              <p class="decision-support__import-rejected">
                Nothing was applied — the file has {{ result.errors.length }} problem(s). A safety knowledge
                base loads whole or not at all.
              </p>
              <ul class="decision-support__import-errors">
                @for (error of result.errors; track $index) {
                  <li>{{ error.section }} row {{ error.rowNumber }}: {{ error.error }}</li>
                }
              </ul>
            }
          }
        </his-emr-section>

        <his-emr-section heading="Import history" [count]="batches().length">
          @if (batches().length === 0) {
            <his-emr-empty message="Nothing has been imported." hint="Hand-entered rules carry no batch; loaded content appears here with its provenance." />
          } @else {
            <p-table [value]="batches()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>File</th>
                  <th>Source</th>
                  <th>Mode</th>
                  <th>Loaded</th>
                  <th>Rules</th>
                  <th>Status</th>
                  <th class="decision-support__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-batch>
                <tr [class.gl-row--inactive]="batch.isRetired">
                  <td class="decision-support__name">{{ batch.fileName }}</td>
                  <td>{{ batch.source }}</td>
                  <td>{{ batch.mode }}</td>
                  <td>{{ batch.importedByName ?? '—' }}<br /><small>{{ batch.importedAt.slice(0, 16).replace('T', ' ') }}</small></td>
                  <td>{{ batch.interactionCount + batch.crossReactivityCount + batch.doseRuleCount }}</td>
                  <td><his-emr-status-badge [value]="batch.isRetired ? 'Retired' : 'Active'" /></td>
                  <td class="decision-support__actions-col">
                    @if (canManage() && !batch.isRetired) {
                      <gl-button variant="danger" (pressed)="retireBatch(batch)">Retire batch</gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>

        <his-emr-section heading="Drug interactions" [count]="rules()?.interactions?.length ?? null">
          @if (canManage()) {
            <gl-button section-actions variant="secondary" (pressed)="toggleForm('interaction')">
              {{ openForm() === 'interaction' ? 'Cancel' : 'Add rule' }}
            </gl-button>
          }

          @if (openForm() === 'interaction') {
            <form [formGroup]="interactionForm" (ngSubmit)="createInteraction()">
              <his-emr-clinical-lookup
                [source]="classSource"
                label="First side — therapeutic class"
                [item]="leftClass()"
                (itemChange)="leftClass.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="medicationSource"
                label="…or a specific medication"
                [item]="leftMedication()"
                (itemChange)="leftMedication.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="classSource"
                label="Second side — therapeutic class"
                [item]="rightClass()"
                (itemChange)="rightClass.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="medicationSource"
                label="…or a specific medication"
                [item]="rightMedication()"
                (itemChange)="rightMedication.set($event)"
              />

              <label class="decision-support__field" for="ds-interaction-severity">
                Severity
                <p-select inputId="ds-interaction-severity" formControlName="severity" [options]="severities" />
              </label>

              <gl-input label="Clinical effect" formControlName="effect" />
              <gl-input label="Management" formControlName="management" />
              <gl-input label="Source (formulary, monograph, committee)" formControlName="source" />

              <div class="decision-support__form-actions">
                <gl-button [loading]="acting()" [disabled]="!canSaveInteraction()" (pressed)="createInteraction()">
                  Add rule
                </gl-button>
              </div>
            </form>
          }

          @if (loading()) {
            <p class="decision-support__meta">Loading rules…</p>
          } @else if ((rules()?.interactions?.length ?? 0) === 0) {
            <his-emr-empty
              message="No interaction rules are loaded."
              hint="Until at least one is entered, no interaction can be detected at prescribing."
            />
          } @else if (rules(); as loaded) {
            <p-table [value]="loaded.interactions" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>Interaction</th>
                  <th>Severity</th>
                  <th>Effect</th>
                  <th>Management</th>
                  <th>Source</th>
                  <th class="decision-support__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-rule>
                <tr [class.gl-row--inactive]="!rule.isActive">
                  <td class="decision-support__name">{{ rule.leftLabel }} ↔ {{ rule.rightLabel }}</td>
                  <td><his-emr-status-badge [value]="rule.severity" kind="severity" /></td>
                  <td>{{ rule.effect }}</td>
                  <td>{{ rule.management ?? '—' }}</td>
                  <td>{{ rule.source }}</td>
                  <td class="decision-support__actions-col">
                    @if (canManage()) {
                      <gl-button variant="secondary" (pressed)="setActive('interaction', rule.id, !rule.isActive)">
                        {{ rule.isActive ? 'Retire' : 'Reinstate' }}
                      </gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>

        <his-emr-section heading="Allergy cross-reactivity" [count]="rules()?.crossReactivity?.length ?? null">
          @if (canManage()) {
            <gl-button section-actions variant="secondary" (pressed)="toggleForm('cross-reactivity')">
              {{ openForm() === 'cross-reactivity' ? 'Cancel' : 'Add rule' }}
            </gl-button>
          }

          @if (openForm() === 'cross-reactivity') {
            <form [formGroup]="crossReactivityForm" (ngSubmit)="createCrossReactivity()">
              <his-emr-clinical-lookup
                [source]="allergenSource"
                label="Recorded allergen"
                [required]="true"
                [item]="allergen()"
                (itemChange)="allergen.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="classSource"
                label="Cross-reacts with therapeutic class"
                [item]="crossClass()"
                (itemChange)="crossClass.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="medicationSource"
                label="…or a specific medication"
                [item]="crossMedication()"
                (itemChange)="crossMedication.set($event)"
              />

              <label class="decision-support__field" for="ds-cross-severity">
                Severity
                <p-select inputId="ds-cross-severity" formControlName="severity" [options]="severities" />
              </label>

              <gl-input label="Note for the prescriber" formControlName="note" />
              <gl-input label="Source" formControlName="source" />

              <div class="decision-support__form-actions">
                <gl-button [loading]="acting()" [disabled]="!canSaveCrossReactivity()" (pressed)="createCrossReactivity()">
                  Add rule
                </gl-button>
              </div>
            </form>
          }

          @if ((rules()?.crossReactivity?.length ?? 0) === 0 && !loading()) {
            <his-emr-empty
              message="No cross-reactivity rules are loaded."
              hint="Without these, a recorded allergy only matches drugs whose name contains the allergen."
            />
          } @else if (rules(); as loaded) {
            <p-table [value]="loaded.crossReactivity" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>Allergen</th>
                  <th>Cross-reacts with</th>
                  <th>Severity</th>
                  <th>Note</th>
                  <th>Source</th>
                  <th class="decision-support__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-rule>
                <tr [class.gl-row--inactive]="!rule.isActive">
                  <td class="decision-support__name">{{ rule.allergenLabel }}</td>
                  <td>{{ rule.medicationLabel }}</td>
                  <td><his-emr-status-badge [value]="rule.severity" kind="severity" /></td>
                  <td>{{ rule.note ?? '—' }}</td>
                  <td>{{ rule.source }}</td>
                  <td class="decision-support__actions-col">
                    @if (canManage()) {
                      <gl-button variant="secondary" (pressed)="setActive('cross-reactivity', rule.id, !rule.isActive)">
                        {{ rule.isActive ? 'Retire' : 'Reinstate' }}
                      </gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>

        <his-emr-section heading="Dose limits" [count]="rules()?.doseRules?.length ?? null">
          @if (canManage()) {
            <gl-button section-actions variant="secondary" (pressed)="toggleForm('dose')">
              {{ openForm() === 'dose' ? 'Cancel' : 'Add rule' }}
            </gl-button>
          }

          @if (openForm() === 'dose') {
            <form [formGroup]="doseForm" (ngSubmit)="createDoseRule()">
              <his-emr-clinical-lookup
                [source]="medicationSource"
                label="Medication"
                [required]="true"
                [item]="doseMedication()"
                (itemChange)="doseMedication.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="doseUnitSource"
                label="Dose unit"
                [item]="doseUnit()"
                (itemChange)="doseUnit.set($event)"
              />

              <label class="decision-support__field" for="ds-dose-route">
                Route (blank = all routes)
                <p-select
                  inputId="ds-dose-route"
                  formControlName="route"
                  [options]="routes"
                  placeholder="All routes"
                  [showClear]="true"
                />
              </label>

              <label class="decision-support__field" for="ds-dose-min-age">
                Minimum age (years)
                <p-inputnumber inputId="ds-dose-min-age" formControlName="minAgeYears" [min]="0" [max]="130" />
              </label>
              <label class="decision-support__field" for="ds-dose-max-age">
                Maximum age (years)
                <p-inputnumber inputId="ds-dose-max-age" formControlName="maxAgeYears" [min]="0" [max]="130" />
              </label>
              <label class="decision-support__field" for="ds-dose-min">
                Minimum single dose
                <p-inputnumber inputId="ds-dose-min" formControlName="minSingleDose" [min]="0" [maxFractionDigits]="4" />
              </label>
              <label class="decision-support__field" for="ds-dose-max">
                Maximum single dose
                <p-inputnumber inputId="ds-dose-max" formControlName="maxSingleDose" [min]="0" [maxFractionDigits]="4" />
              </label>
              <label class="decision-support__field" for="ds-dose-per-kg">
                Maximum per kg (weight-based)
                <p-inputnumber inputId="ds-dose-per-kg" formControlName="maxSingleDosePerKg" [min]="0" [maxFractionDigits]="4" />
              </label>

              <gl-input label="Source" formControlName="source" />

              <div class="decision-support__form-actions">
                <gl-button [loading]="acting()" [disabled]="!canSaveDoseRule()" (pressed)="createDoseRule()">Add rule</gl-button>
              </div>
            </form>
          }

          @if ((rules()?.doseRules?.length ?? 0) === 0 && !loading()) {
            <his-emr-empty
              message="No dose limits are loaded."
              hint="Weight-based limits are what make dose checking useful on a children's ward."
            />
          } @else if (rules(); as loaded) {
            <p-table [value]="loaded.doseRules" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>Medication</th>
                  <th>Route</th>
                  <th>Age band</th>
                  <th>Single dose</th>
                  <th>Per kg</th>
                  <th>Source</th>
                  <th class="decision-support__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-rule>
                <tr [class.gl-row--inactive]="!rule.isActive">
                  <td class="decision-support__name">{{ rule.medicationLabel }}</td>
                  <td>{{ rule.route ?? 'All' }}</td>
                  <td>{{ ageBand(rule) }}</td>
                  <td>{{ doseRange(rule) }}</td>
                  <td>{{ rule.maxSingleDosePerKg ? rule.maxSingleDosePerKg + ' ' + rule.doseUnitLabel + '/kg' : '—' }}</td>
                  <td>{{ rule.source }}</td>
                  <td class="decision-support__actions-col">
                    @if (canManage()) {
                      <gl-button variant="secondary" (pressed)="setActive('dose', rule.id, !rule.isActive)">
                        {{ rule.isActive ? 'Retire' : 'Reinstate' }}
                      </gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class DecisionSupportPage {
  private readonly decisionSupportService = inject(DecisionSupportService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly rules = signal<DecisionSupportRules | null>(null);
  protected readonly loading = signal(true);
  protected readonly acting = signal(false);
  protected readonly openForm = signal<DecisionSupportRuleType | null>(null);

  protected readonly canManage = computed(() => this.permissionService.hasPermission('emr:decision-support:manage'));

  protected readonly severities = SEVERITIES;
  protected readonly routes = ROUTES;

  protected readonly classSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'therapeutic-class' };
  protected readonly allergenSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'allergen' };
  protected readonly doseUnitSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'dose-unit' };
  protected readonly medicationSource: ClinicalLookupSource = { kind: 'medications' };

  protected readonly leftClass = signal<ClinicalLookupItem | null>(null);
  protected readonly leftMedication = signal<ClinicalLookupItem | null>(null);
  protected readonly rightClass = signal<ClinicalLookupItem | null>(null);
  protected readonly rightMedication = signal<ClinicalLookupItem | null>(null);
  protected readonly allergen = signal<ClinicalLookupItem | null>(null);
  protected readonly crossClass = signal<ClinicalLookupItem | null>(null);
  protected readonly crossMedication = signal<ClinicalLookupItem | null>(null);
  protected readonly doseMedication = signal<ClinicalLookupItem | null>(null);
  protected readonly doseUnit = signal<ClinicalLookupItem | null>(null);

  protected readonly interactionForm = this.formBuilder.nonNullable.group({
    severity: ['Critical' as AlertSeverity, Validators.required],
    effect: ['', Validators.required],
    management: [''],
    source: ['', Validators.required],
  });

  protected readonly crossReactivityForm = this.formBuilder.nonNullable.group({
    severity: ['Warning' as AlertSeverity, Validators.required],
    note: [''],
    source: ['', Validators.required],
  });

  protected readonly doseForm = this.formBuilder.nonNullable.group({
    route: [null as string | null],
    minAgeYears: [null as number | null],
    maxAgeYears: [null as number | null],
    minSingleDose: [null as number | null],
    maxSingleDose: [null as number | null],
    maxSingleDosePerKg: [null as number | null],
    source: ['', Validators.required],
  });

  protected readonly batches = signal<ImportBatch[]>([]);
  protected readonly importOpen = signal(false);
  protected readonly importing = signal(false);
  protected readonly importResult = signal<ImportResult | null>(null);
  protected readonly pendingFileName = signal<string | null>(null);
  protected readonly pendingCsv = signal<string | null>(null);
  private pendingJson: Partial<ImportPayload> | null = null;

  protected readonly importModes = ['Merge', 'Replace'];
  protected readonly csvSections: CsvSection[] = ['interactions', 'crossReactivity', 'doseRules'];

  protected readonly importForm = this.formBuilder.nonNullable.group({
    mode: ['Merge' as 'Merge' | 'Replace', Validators.required],
    csvSection: ['interactions' as CsvSection, Validators.required],
    source: ['', Validators.required],
  });

  constructor() {
    this.load();
    this.loadBatches();
  }

  protected exportJson(): void {
    this.decisionSupportService.exportRules(true).subscribe({
      next: (exported) =>
        downloadFile('decision-support-rules.json', JSON.stringify(exported, null, 2), 'application/json'),
      error: () => this.toastService.error('Failed to export the knowledge base.'),
    });
  }

  protected exportCsv(section: CsvSection): void {
    this.decisionSupportService.exportRules(true).subscribe({
      next: (exported) =>
        downloadFile(`decision-support-${section}.csv`, exportToCsv(section, exported as never), 'text/csv'),
      error: () => this.toastService.error('Failed to export the knowledge base.'),
    });
  }

  protected onImportFile(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    this.pendingCsv.set(null);
    this.pendingJson = null;
    this.pendingFileName.set(null);
    this.importResult.set(null);

    if (!file) {
      return;
    }

    const reader = new FileReader();
    reader.onload = () => {
      const text = String(reader.result ?? '');
      this.pendingFileName.set(file.name);

      if (file.name.toLowerCase().endsWith('.json')) {
        try {
          const parsed = JSON.parse(text) as Partial<ImportPayload>;
          this.pendingJson = parsed;
        } catch {
          this.toastService.error('The file is not valid JSON.');
          this.pendingFileName.set(null);
        }
      } else {
        this.pendingCsv.set(text);
      }
    };
    reader.readAsText(file);
  }

  protected canImport(): boolean {
    return this.importForm.valid && this.pendingFileName() !== null;
  }

  protected runImport(): void {
    if (!this.canImport()) {
      return;
    }

    const value = this.importForm.getRawValue();
    let payload: ImportPayload;

    try {
      const csv = this.pendingCsv();
      const sections = csv !== null ? csvToPayloadSection(value.csvSection, csv) : (this.pendingJson ?? {});

      payload = {
        fileName: this.pendingFileName() ?? 'unnamed',
        source: value.source,
        mode: value.mode,
        interactions: sections.interactions ?? [],
        crossReactivity: sections.crossReactivity ?? [],
        doseRules: sections.doseRules ?? [],
      };
    } catch (error) {
      this.toastService.error(error instanceof Error ? error.message : 'The file could not be read.');
      return;
    }

    this.importing.set(true);

    this.decisionSupportService.import(payload).subscribe({
      next: (result) => {
        this.importing.set(false);
        this.importResult.set(result);

        if (result.applied) {
          this.toastService.success('Knowledge base loaded.');
          this.importOpen.set(false);
          this.load();
          this.loadBatches();
        }
      },
      error: () => {
        this.importing.set(false);
        this.toastService.error('The import failed. Nothing was applied.');
      },
    });
  }

  protected retireBatch(batch: ImportBatch): void {
    this.decisionSupportService.retireBatch(batch.id).subscribe({
      next: () => {
        this.toastService.success('Batch retired — every rule it loaded is now inactive.');
        this.load();
        this.loadBatches();
      },
      error: () => this.toastService.error('Failed to retire the batch. No change was saved.'),
    });
  }

  private loadBatches(): void {
    this.decisionSupportService.listBatches().subscribe({
      next: (batches) => this.batches.set(batches),
      error: () => this.batches.set([]),
    });
  }

  protected ageBand(rule: { minAgeYears: number | null; maxAgeYears: number | null }): string {
    if (rule.minAgeYears === null && rule.maxAgeYears === null) {
      return 'Any age';
    }

    if (rule.minAgeYears === null) {
      return `Up to ${rule.maxAgeYears}`;
    }

    return rule.maxAgeYears === null ? `${rule.minAgeYears}+` : `${rule.minAgeYears}–${rule.maxAgeYears}`;
  }

  protected doseRange(rule: { minSingleDose: number | null; maxSingleDose: number | null; doseUnitLabel: string }): string {
    if (rule.minSingleDose === null && rule.maxSingleDose === null) {
      return '—';
    }

    const min = rule.minSingleDose === null ? '' : `${rule.minSingleDose}`;
    const max = rule.maxSingleDose === null ? '' : `${rule.maxSingleDose}`;

    return `${min}${min && max ? '–' : ''}${max} ${rule.doseUnitLabel}`;
  }

  protected toggleForm(type: DecisionSupportRuleType): void {
    this.openForm.set(this.openForm() === type ? null : type);
  }

  protected canSaveInteraction(): boolean {
    const hasLeft = this.leftClass() !== null || this.leftMedication() !== null;
    const hasRight = this.rightClass() !== null || this.rightMedication() !== null;

    return this.interactionForm.valid && hasLeft && hasRight;
  }

  protected canSaveCrossReactivity(): boolean {
    const hasTarget = this.crossClass() !== null || this.crossMedication() !== null;
    return this.crossReactivityForm.valid && this.allergen() !== null && hasTarget;
  }

  protected canSaveDoseRule(): boolean {
    const value = this.doseForm.getRawValue();
    const hasLimit = value.minSingleDose !== null || value.maxSingleDose !== null || value.maxSingleDosePerKg !== null;

    return this.doseForm.valid && this.doseMedication() !== null && this.doseUnit() !== null && hasLimit;
  }

  protected createInteraction(): void {
    if (!this.canSaveInteraction()) {
      return;
    }

    const value = this.interactionForm.getRawValue();
    const leftMedication = this.leftMedication();
    const rightMedication = this.rightMedication();
    const leftClass = this.leftClass();
    const rightClass = this.rightClass();
    this.acting.set(true);

    this.decisionSupportService
      .createInteraction({
        leftLabel: leftMedication?.nameEn ?? leftClass?.nameEn ?? '',
        rightLabel: rightMedication?.nameEn ?? rightClass?.nameEn ?? '',
        severity: value.severity,
        effect: value.effect,
        source: value.source,
        leftMedicationDefinitionId: leftMedication?.id ?? null,
        leftTherapeuticClassItemId: leftMedication ? null : (leftClass?.id ?? null),
        rightMedicationDefinitionId: rightMedication?.id ?? null,
        rightTherapeuticClassItemId: rightMedication ? null : (rightClass?.id ?? null),
        management: value.management || null,
      })
      .subscribe({
        next: () => this.afterSave('Interaction rule added.', () => {
          this.leftClass.set(null);
          this.leftMedication.set(null);
          this.rightClass.set(null);
          this.rightMedication.set(null);
          this.interactionForm.reset({ severity: 'Critical', effect: '', management: '', source: value.source });
        }),
        error: () => this.afterError(),
      });
  }

  protected createCrossReactivity(): void {
    if (!this.canSaveCrossReactivity()) {
      return;
    }

    const value = this.crossReactivityForm.getRawValue();
    const allergen = this.allergen();
    const crossMedication = this.crossMedication();
    const crossClass = this.crossClass();

    if (!allergen) {
      return;
    }

    this.acting.set(true);

    this.decisionSupportService
      .createCrossReactivity({
        allergenItemId: allergen.id,
        allergenLabel: allergen.nameEn,
        medicationLabel: crossMedication?.nameEn ?? crossClass?.nameEn ?? '',
        severity: value.severity,
        source: value.source,
        medicationDefinitionId: crossMedication?.id ?? null,
        therapeuticClassItemId: crossMedication ? null : (crossClass?.id ?? null),
        note: value.note || null,
      })
      .subscribe({
        next: () => this.afterSave('Cross-reactivity rule added.', () => {
          this.allergen.set(null);
          this.crossClass.set(null);
          this.crossMedication.set(null);
          this.crossReactivityForm.reset({ severity: 'Warning', note: '', source: value.source });
        }),
        error: () => this.afterError(),
      });
  }

  protected createDoseRule(): void {
    if (!this.canSaveDoseRule()) {
      return;
    }

    const value = this.doseForm.getRawValue();
    const medication = this.doseMedication();
    const unit = this.doseUnit();

    if (!medication || !unit) {
      return;
    }

    this.acting.set(true);

    this.decisionSupportService
      .createDoseRule({
        medicationDefinitionId: medication.id,
        medicationLabel: medication.nameEn,
        doseUnitLabel: unit.nameEn,
        source: value.source,
        doseUnitItemId: unit.id,
        route: value.route,
        minAgeYears: value.minAgeYears,
        maxAgeYears: value.maxAgeYears,
        minSingleDose: value.minSingleDose,
        maxSingleDose: value.maxSingleDose,
        maxSingleDosePerKg: value.maxSingleDosePerKg,
      })
      .subscribe({
        next: () => this.afterSave('Dose limit added.', () => {
          this.doseMedication.set(null);
          this.doseUnit.set(null);
          this.doseForm.reset({
            route: null,
            minAgeYears: null,
            maxAgeYears: null,
            minSingleDose: null,
            maxSingleDose: null,
            maxSingleDosePerKg: null,
            source: value.source,
          });
        }),
        error: () => this.afterError(),
      });
  }

  protected setActive(ruleType: DecisionSupportRuleType, id: string, isActive: boolean): void {
    this.decisionSupportService.setActive(ruleType, id, isActive).subscribe({
      next: () => {
        this.toastService.success(isActive ? 'Rule reinstated.' : 'Rule retired.');
        this.load();
      },
      error: () => this.toastService.error('Failed to change the rule. No change was saved.'),
    });
  }

  private afterSave(message: string, reset: () => void): void {
    this.toastService.success(message);
    this.acting.set(false);
    reset();
    this.load();
  }

  private afterError(): void {
    this.toastService.error('Failed to save the rule. Nothing was saved.');
    this.acting.set(false);
  }

  private load(): void {
    this.loading.set(true);

    this.decisionSupportService.listRules().subscribe({
      next: (rules) => {
        this.rules.set(rules);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the decision-support rules.');
        this.loading.set(false);
      },
    });
  }
}
