import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
import { EmrEnumPipe } from '../shared/enum-label';
import { EmrWhenPipe } from '../shared/local-time';

const SEVERITIES: AlertSeverity[] = ['Info', 'Warning', 'Critical'];
const CSV_SECTION_LABEL_KEYS: Record<CsvSection, string> = {
  interactions: 'emr.s.csvSectionInteractions',
  crossReactivity: 'emr.s.csvSectionCrossReactivity',
  doseRules: 'emr.s.csvSectionDoseRules',
};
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
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, 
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
          <h1>{{ 'emr.s.decisionSupportRules' | translate }}</h1>
        </header>

        <p class="decision-support__warning">
          {{ 'emr.s.thePrescribingChecksEvaluateOnlyTheRulesBelo' | translate }}
        </p>

        @if (rules(); as loaded) {
          <p class="decision-support__coverage">
            {{
              'emr.s.decisionSupportCoverage'
                | translate
                  : {
                      interactions: loaded.coverage.activeInteractionRules,
                      crossReactivity: loaded.coverage.activeCrossReactivityRules,
                      dose: loaded.coverage.activeDoseRules,
                      classified: loaded.coverage.medicationsWithATherapeuticClass,
                      total: loaded.coverage.totalMedications
                    }
            }}
          </p>
        }

        <his-emr-section [heading]="'emr.s.knowledgeBaseFiles' | translate" [subtitle]="'emr.s.licensedContentProvenance' | translate">
          <div class="decision-support__files">
            <gl-button variant="secondary" (pressed)="exportJson()">{{ 'emr.s.exportJson' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="exportCsv('interactions')">{{ 'emr.s.interactionsCsv' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="exportCsv('crossReactivity')">{{ 'emr.s.crossReactivityCsv' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="exportCsv('doseRules')">{{ 'emr.s.doseRulesCsv' | translate }}</gl-button>
            @if (canManage()) {
              <gl-button (pressed)="importOpen.set(!importOpen())">{{ importOpen() ? ('emr.s.cancelImport' | translate) : ('emr.s.import' | translate) }}</gl-button>
            }
          </div>

          @if (importOpen()) {
            <form [formGroup]="importForm" (ngSubmit)="runImport()">
              <label class="decision-support__field decision-support__field--wide" for="ds-import-file">
                {{ 'emr.s.fileTheExportedJsonOrOneSectionSCsv' | translate }}
                <input id="ds-import-file" type="file" accept=".json,.csv" (change)="onImportFile($event)" />
              </label>

              @if (pendingCsv()) {
                <label class="decision-support__field" for="ds-import-section">
                  {{ 'emr.s.whichRulesDoesThisCsvCarry' | translate }}
                  <p-select inputId="ds-import-section" formControlName="csvSection" [options]="csvSections()" optionLabel="label" optionValue="value" />
                </label>
              }

              <label class="decision-support__field" for="ds-import-mode">
                {{ 'emr.s.mode' | translate }}
                <p-select inputId="ds-import-mode" formControlName="mode" [options]="importModes()" optionLabel="label" optionValue="value" />
              </label>
              <p class="decision-support__meta">
                {{ 'emr.s.mergeAddsAlongsideTheActiveRulesReplaceRetir' | translate }}
              </p>

              <gl-input [label]="'emr.s.contentSourcePublisherFormularyYearCommittee' | translate" formControlName="source" />

              <div class="decision-support__form-actions">
                <gl-button [loading]="importing()" [disabled]="!canImport()" (pressed)="runImport()">
                  {{ 'emr.s.import' | translate }}{{ pendingFileName() ? ' ' + pendingFileName() : '' }}
                </gl-button>
              </div>
            </form>
          }

          @if (importResult(); as result) {
            @if (result.applied) {
              <p class="decision-support__meta">
                {{
                  'emr.s.importResultApplied'
                    | translate
                      : { interactions: result.interactionCount, crossReactivity: result.crossReactivityCount, dose: result.doseRuleCount }
                }}
              </p>
            } @else {
              <p class="decision-support__import-rejected">
                {{ 'emr.s.importResultRejected' | translate: { count: result.errors.length } }}
              </p>
              <ul class="decision-support__import-errors">
                @for (error of result.errors; track $index) {
                  <li>{{ 'emr.s.importErrorRow' | translate: { section: error.section, row: error.rowNumber, error: error.error } }}</li>
                }
              </ul>
            }
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.importHistory' | translate" [count]="batches().length">
          @if (batches().length === 0) {
            <his-emr-empty [message]="'emr.s.nothingHasBeenImported' | translate" [hint]="'emr.s.importHistoryEmptyHint' | translate" />
          } @else {
            <p-table [value]="batches()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.file' | translate }}</th>
                  <th>{{ 'emr.s.source' | translate }}</th>
                  <th>{{ 'emr.s.mode' | translate }}</th>
                  <th>{{ 'emr.s.loaded' | translate }}</th>
                  <th>{{ 'emr.s.rules' | translate }}</th>
                  <th>{{ 'emr.s.status' | translate }}</th>
                  <th class="decision-support__actions-col">{{ 'emr.s.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-batch>
                <tr [class.gl-row--inactive]="batch.isRetired">
                  <td class="decision-support__name">{{ batch.fileName }}</td>
                  <td>{{ batch.source }}</td>
                  <td>{{ 'emr.s.importMode' + batch.mode | translate }}</td>
                  <td>{{ batch.importedByName ?? '—' }}<br /><small>{{ batch.importedAt | emrWhen }}</small></td>
                  <td>{{ batch.interactionCount + batch.crossReactivityCount + batch.doseRuleCount }}</td>
                  <td><his-emr-status-badge [value]="batch.isRetired ? 'Retired' : 'Active'" /></td>
                  <td class="decision-support__actions-col">
                    @if (canManage() && !batch.isRetired) {
                      <gl-button variant="danger" (pressed)="retireBatch(batch)">{{ 'emr.s.retireBatch' | translate }}</gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.drugInteractions' | translate" [count]="rules()?.interactions?.length ?? null">
          @if (canManage()) {
            <gl-button section-actions variant="secondary" (pressed)="toggleForm('interaction')">
              {{ (openForm() === 'interaction' ? 'emr.s.cancel' : 'emr.s.addRule') | translate }}
            </gl-button>
          }

          @if (openForm() === 'interaction') {
            <form [formGroup]="interactionForm" (ngSubmit)="createInteraction()">
              <his-emr-clinical-lookup
                [source]="classSource"
                [label]="'emr.s.firstSideTherapeuticClass' | translate"
                [item]="leftClass()"
                (itemChange)="leftClass.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="medicationSource"
                [label]="'emr.s.orASpecificMedication' | translate"
                [item]="leftMedication()"
                (itemChange)="leftMedication.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="classSource"
                [label]="'emr.s.secondSideTherapeuticClass' | translate"
                [item]="rightClass()"
                (itemChange)="rightClass.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="medicationSource"
                [label]="'emr.s.orASpecificMedication' | translate"
                [item]="rightMedication()"
                (itemChange)="rightMedication.set($event)"
              />

              <label class="decision-support__field" for="ds-interaction-severity">
                {{ 'emr.s.severity' | translate }}
                <p-select inputId="ds-interaction-severity" formControlName="severity" [options]="severities">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              <gl-input [label]="'emr.s.clinicalEffect' | translate" formControlName="effect" />
              <gl-input [label]="'emr.s.management' | translate" formControlName="management" />
              <gl-input [label]="'emr.s.sourceFormularyMonographCommittee' | translate" formControlName="source" />

              <div class="decision-support__form-actions">
                <gl-button [loading]="acting()" [disabled]="!canSaveInteraction()" (pressed)="createInteraction()">{{ 'emr.s.addRule' | translate }}</gl-button>
              </div>
            </form>
          }

          @if (loading()) {
            <p class="decision-support__meta">{{ 'emr.s.loadingRules' | translate }}</p>
          } @else if ((rules()?.interactions?.length ?? 0) === 0) {
            <his-emr-empty
              [message]="'emr.s.noInteractionRulesAreLoaded' | translate"
              [hint]="'emr.s.untilAtLeastOneIsEnteredNoInteractionCanBeDe' | translate"
            />
          } @else if (rules(); as loaded) {
            <p-table [value]="loaded.interactions" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.interaction' | translate }}</th>
                  <th>{{ 'emr.s.severity' | translate }}</th>
                  <th>{{ 'emr.s.effect' | translate }}</th>
                  <th>{{ 'emr.s.management' | translate }}</th>
                  <th>{{ 'emr.s.source' | translate }}</th>
                  <th class="decision-support__actions-col">{{ 'emr.s.actions' | translate }}</th>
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
                        {{ rule.isActive ? ('emr.s.retire' | translate) : ('emr.s.reinstate' | translate) }}
                      </gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.allergyCrossReactivity' | translate" [count]="rules()?.crossReactivity?.length ?? null">
          @if (canManage()) {
            <gl-button section-actions variant="secondary" (pressed)="toggleForm('cross-reactivity')">
              {{ (openForm() === 'cross-reactivity' ? 'emr.s.cancel' : 'emr.s.addRule') | translate }}
            </gl-button>
          }

          @if (openForm() === 'cross-reactivity') {
            <form [formGroup]="crossReactivityForm" (ngSubmit)="createCrossReactivity()">
              <his-emr-clinical-lookup
                [source]="allergenSource"
                [label]="'emr.s.recordedAllergen' | translate"
                [required]="true"
                [item]="allergen()"
                (itemChange)="allergen.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="classSource"
                [label]="'emr.s.crossReactsWithTherapeuticClass' | translate"
                [item]="crossClass()"
                (itemChange)="crossClass.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="medicationSource"
                [label]="'emr.s.orASpecificMedication' | translate"
                [item]="crossMedication()"
                (itemChange)="crossMedication.set($event)"
              />

              <label class="decision-support__field" for="ds-cross-severity">
                {{ 'emr.s.severity' | translate }}
                <p-select inputId="ds-cross-severity" formControlName="severity" [options]="severities">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              <gl-input [label]="'emr.s.noteForThePrescriber' | translate" formControlName="note" />
              <gl-input [label]="'emr.s.source' | translate" formControlName="source" />

              <div class="decision-support__form-actions">
                <gl-button [loading]="acting()" [disabled]="!canSaveCrossReactivity()" (pressed)="createCrossReactivity()">{{ 'emr.s.addRule' | translate }}</gl-button>
              </div>
            </form>
          }

          @if ((rules()?.crossReactivity?.length ?? 0) === 0 && !loading()) {
            <his-emr-empty
              [message]="'emr.s.noCrossReactivityRulesAreLoaded' | translate"
              [hint]="'emr.s.withoutTheseARecordedAllergyOnlyMatchesDrugs' | translate"
            />
          } @else if (rules(); as loaded) {
            <p-table [value]="loaded.crossReactivity" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.allergen' | translate }}</th>
                  <th>{{ 'emr.s.crossReactsWith' | translate }}</th>
                  <th>{{ 'emr.s.severity' | translate }}</th>
                  <th>{{ 'emr.s.note' | translate }}</th>
                  <th>{{ 'emr.s.source' | translate }}</th>
                  <th class="decision-support__actions-col">{{ 'emr.s.actions' | translate }}</th>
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
                        {{ rule.isActive ? ('emr.s.retire' | translate) : ('emr.s.reinstate' | translate) }}
                      </gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.doseLimits' | translate" [count]="rules()?.doseRules?.length ?? null">
          @if (canManage()) {
            <gl-button section-actions variant="secondary" (pressed)="toggleForm('dose')">
              {{ (openForm() === 'dose' ? 'emr.s.cancel' : 'emr.s.addRule') | translate }}
            </gl-button>
          }

          @if (openForm() === 'dose') {
            <form [formGroup]="doseForm" (ngSubmit)="createDoseRule()">
              <his-emr-clinical-lookup
                [source]="medicationSource"
                [label]="'emr.s.medication' | translate"
                [required]="true"
                [item]="doseMedication()"
                (itemChange)="doseMedication.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="doseUnitSource"
                [label]="'emr.s.doseUnit2' | translate"
                [item]="doseUnit()"
                (itemChange)="doseUnit.set($event)"
              />

              <label class="decision-support__field" for="ds-dose-route">
                {{ 'emr.s.routeBlankAllRoutes' | translate }}
                <p-select
                  inputId="ds-dose-route"
                  formControlName="route"
                  [options]="routes"
                  [placeholder]="'emr.s.allRoutes' | translate"
                  [showClear]="true">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              <label class="decision-support__field" for="ds-dose-min-age">
                {{ 'emr.s.minimumAgeYears' | translate }}
                <p-inputnumber inputId="ds-dose-min-age" formControlName="minAgeYears" [min]="0" [max]="130" />
              </label>
              <label class="decision-support__field" for="ds-dose-max-age">
                {{ 'emr.s.maximumAgeYears' | translate }}
                <p-inputnumber inputId="ds-dose-max-age" formControlName="maxAgeYears" [min]="0" [max]="130" />
              </label>
              <label class="decision-support__field" for="ds-dose-min">
                {{ 'emr.s.minimumSingleDose' | translate }}
                <p-inputnumber inputId="ds-dose-min" formControlName="minSingleDose" [min]="0" [maxFractionDigits]="4" />
              </label>
              <label class="decision-support__field" for="ds-dose-max">
                {{ 'emr.s.maximumSingleDose' | translate }}
                <p-inputnumber inputId="ds-dose-max" formControlName="maxSingleDose" [min]="0" [maxFractionDigits]="4" />
              </label>
              <label class="decision-support__field" for="ds-dose-per-kg">
                {{ 'emr.s.maximumPerKgWeightBased' | translate }}
                <p-inputnumber inputId="ds-dose-per-kg" formControlName="maxSingleDosePerKg" [min]="0" [maxFractionDigits]="4" />
              </label>

              <gl-input [label]="'emr.s.source' | translate" formControlName="source" />

              <div class="decision-support__form-actions">
                <gl-button [loading]="acting()" [disabled]="!canSaveDoseRule()" (pressed)="createDoseRule()">{{ 'emr.s.addRule' | translate }}</gl-button>
              </div>
            </form>
          }

          @if ((rules()?.doseRules?.length ?? 0) === 0 && !loading()) {
            <his-emr-empty
              [message]="'emr.s.noDoseLimitsAreLoaded' | translate"
              [hint]="'emr.s.weightBasedLimitsAreWhatMakeDoseCheckingUsef' | translate"
            />
          } @else if (rules(); as loaded) {
            <p-table [value]="loaded.doseRules" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.medication' | translate }}</th>
                  <th>{{ 'emr.s.route' | translate }}</th>
                  <th>{{ 'emr.s.ageBand' | translate }}</th>
                  <th>{{ 'emr.s.singleDose' | translate }}</th>
                  <th>{{ 'emr.s.perKg' | translate }}</th>
                  <th>{{ 'emr.s.source' | translate }}</th>
                  <th class="decision-support__actions-col">{{ 'emr.s.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-rule>
                <tr [class.gl-row--inactive]="!rule.isActive">
                  <td class="decision-support__name">{{ rule.medicationLabel }}</td>
                  <td>{{ rule.route ?? ('emr.s.all' | translate) }}</td>
                  <td>{{ ageBand(rule) }}</td>
                  <td>{{ doseRange(rule) }}</td>
                  <td>{{ rule.maxSingleDosePerKg ? rule.maxSingleDosePerKg + ' ' + rule.doseUnitLabel + '/kg' : '—' }}</td>
                  <td>{{ rule.source }}</td>
                  <td class="decision-support__actions-col">
                    @if (canManage()) {
                      <gl-button variant="secondary" (pressed)="setActive('dose', rule.id, !rule.isActive)">
                        {{ rule.isActive ? ('emr.s.retire' | translate) : ('emr.s.reinstate' | translate) }}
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
  private readonly translate = inject(TranslateService);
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

  protected readonly importModes = computed(() => {
    this.translate.currentLang();
    return (['Merge', 'Replace'] as const).map((value) => ({ value, label: this.translate.instant(`emr.s.importMode${value}`) }));
  });
  protected readonly csvSections = computed(() => {
    this.translate.currentLang();
    return (['interactions', 'crossReactivity', 'doseRules'] as CsvSection[]).map((value) => ({
      value,
      label: this.translate.instant(CSV_SECTION_LABEL_KEYS[value]),
    }));
  });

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
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToExportKnowledgeBase')),
    });
  }

  protected exportCsv(section: CsvSection): void {
    this.decisionSupportService.exportRules(true).subscribe({
      next: (exported) =>
        downloadFile(`decision-support-${section}.csv`, exportToCsv(section, exported as never), 'text/csv'),
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToExportKnowledgeBase')),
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
          this.toastService.error(this.translate.instant('emr.s.fileNotValidJson'));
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
      this.toastService.error(error instanceof Error ? error.message : this.translate.instant('emr.s.fileCouldNotBeRead'));
      return;
    }

    this.importing.set(true);

    this.decisionSupportService.import(payload).subscribe({
      next: (result) => {
        this.importing.set(false);
        this.importResult.set(result);

        if (result.applied) {
          this.toastService.success(this.translate.instant('emr.s.knowledgeBaseLoaded'));
          this.importOpen.set(false);
          this.load();
          this.loadBatches();
        }
      },
      error: () => {
        this.importing.set(false);
        this.toastService.error(this.translate.instant('emr.s.importFailedNothingApplied'));
      },
    });
  }

  protected retireBatch(batch: ImportBatch): void {
    this.decisionSupportService.retireBatch(batch.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.batchRetired'));
        this.load();
        this.loadBatches();
      },
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToRetireBatch')),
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
      return this.translate.instant('emr.s.anyAge');
    }

    if (rule.minAgeYears === null) {
      return this.translate.instant('emr.s.upToAge', { age: rule.maxAgeYears });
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
        next: () => this.afterSave(this.translate.instant('emr.s.interactionRuleAdded'), () => {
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
        next: () => this.afterSave(this.translate.instant('emr.s.crossReactivityRuleAdded'), () => {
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
        next: () => this.afterSave(this.translate.instant('emr.s.doseLimitAdded'), () => {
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
        this.toastService.success(this.translate.instant(isActive ? 'emr.s.ruleReinstated' : 'emr.s.ruleRetired'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToChangeRule')),
    });
  }

  private afterSave(message: string, reset: () => void): void {
    this.toastService.success(message);
    this.acting.set(false);
    reset();
    this.load();
  }

  private afterError(): void {
    this.toastService.error(this.translate.instant('emr.s.failedToSaveRule'));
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadDecisionSupportRules'));
        this.loading.set(false);
      },
    });
  }
}
