import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  statusBadgeTone, ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Position } from '../positions/position.models';
import { PositionService } from '../positions/position.service';
import {
  COMPETENCY_ASSESSMENT_RESULTS,
  COMPETENCY_LEVELS,
  COMPETENCY_TYPES,
  Competency,
  CompetencyAssessment,
  EmployeeCompetency,
  PositionCompetency,
} from './competency.models';
import { CompetencyService } from './competency.service';

type CompetenciesTab = 'catalog' | 'positions' | 'assessments';

@Component({
  selector: 'his-hr-competencies-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DynamicFormComponent,
    FormsModule,
    CheckboxModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TabsModule,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'competencies.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="catalog">{{ 'competencies.tabs.catalog' | translate }}</p-tab>
            <p-tab value="positions">{{ 'competencies.tabs.positions' | translate }}</p-tab>
            <p-tab value="assessments">{{ 'competencies.tabs.assessments' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'catalog') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'competencies.catalog.newTitle' | translate }}</h2>

              <form (ngSubmit)="createCatalogEntry()" class="master-data-page__form">
                <pf-dynamic-form [definition]="catalogFormDefinition()" [form]="catalogForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingCatalogEntry()" [disabled]="!catalogFormState.valid()" (pressed)="createCatalogEntry()">
                    {{ 'competencies.catalog.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="catalog()"
                [columns]="catalogColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'competencies.catalog.listTitle' | translate"
                [showFiltersButton]="true"
                [activeFilterSummary]="catalogFilterSummary()"
                (clearFilters)="showInactiveCatalog.set(false); loadCatalog()"
                [rowActions]="catalogRowActions()"
              >
                <ng-template glFilters>
                  <label class="master-data-page__toggle" for="competency-show-inactive">
                    <p-checkbox
                      inputId="competency-show-inactive"
                      [binary]="true"
                      [ngModel]="showInactiveCatalog()"
                      (onChange)="toggleShowInactiveCatalog()"
                    />
                    {{ 'common.showInactive' | translate }}
                  </label>
                </ng-template>
                <ng-template glCell="status" let-c>
                  <p-tag
                    [severity]="c.isActive ? 'success' : 'secondary'"
                    [value]="(c.isActive ? 'common.active' : 'common.inactive') | translate"
                  />
                </ng-template>
              </gl-data-table>
            </section>
          </div>
        }

        @if (activeTab() === 'positions') {
          <label class="master-data-page__field" for="competency-position">
            {{ 'competencies.positions.positionLabel' | translate }}
            <p-select
              inputId="competency-position"
              [options]="positionOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="selectedPositionId()"
              (ngModelChange)="onPositionChange($event)"
              [ngModelOptions]="{ standalone: true }"
              [placeholder]="'competencies.positions.selectPositionPlaceholder' | translate"
              [showClear]="true"
              [filter]="true"
              fluid
            />
          </label>

          @if (selectedPositionId()) {
            <section class="master-data-page__card">
              <gl-data-table
                [items]="positionCompetencies()"
                [columns]="positionCompetencyColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'competencies.positions.requiredTitle' | translate"
                [rowActions]="positionCompetencyRowActions()"
              />

              <div class="eval-page__row">
                <label class="master-data-page__field" for="competency-link-competency">
                  {{ 'competencies.fields.competency' | translate }}
                  <p-select
                    inputId="competency-link-competency"
                    [(ngModel)]="linkCompetencyIdInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="activeCatalog()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'competencies.fields.selectCompetencyPlaceholder' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="competency-link-level">
                  {{ 'competencies.fields.requiredLevel' | translate }}
                  <p-select
                    inputId="competency-link-level"
                    [(ngModel)]="linkRequiredLevelInput"
                    [ngModelOptions]="{ standalone: true }"
                    [options]="levels()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="competency-link-mandatory">
                  <p-checkbox
                    inputId="competency-link-mandatory"
                    [binary]="true"
                    [(ngModel)]="linkIsMandatoryInput"
                    [ngModelOptions]="{ standalone: true }"
                  />
                  {{ 'competencies.positions.mandatory' | translate }}
                </label>
              </div>
              <div class="master-data-page__form-actions">
                <gl-button [disabled]="!linkCompetencyIdInput" (pressed)="link()">{{ 'competencies.positions.linkButton' | translate }}</gl-button>
              </div>
            </section>
          }
        }

        @if (activeTab() === 'assessments') {
          <label class="master-data-page__field" for="competency-employee">
            {{ 'competencies.assessments.employeeLabel' | translate }}
            <p-select
              inputId="competency-employee"
              [options]="employees()"
              optionLabel="fullName"
              optionValue="id"
              [ngModel]="selectedEmployeeId()"
              (ngModelChange)="onEmployeeChange($event)"
              [ngModelOptions]="{ standalone: true }"
              [placeholder]="'competencies.assessments.selectEmployeePlaceholder' | translate"
              [showClear]="true"
              [filter]="true"
              fluid
            />
          </label>

          @if (selectedEmployeeId()) {
            <div class="master-data-page__grid">
              <section class="master-data-page__card">
                <h2 class="master-data-page__card-title">{{ 'competencies.assessments.recordTitle' | translate }}</h2>

                <form (ngSubmit)="recordAssessment()" class="master-data-page__form">
                  <pf-dynamic-form [definition]="assessmentFormDefinition()" [form]="assessmentForm" />
                  <div class="master-data-page__form-actions">
                    <gl-button [loading]="recordingAssessment()" [disabled]="!assessmentFormState.valid()" (pressed)="recordAssessment()">
                      {{ 'competencies.assessments.recordButton' | translate }}
                    </gl-button>
                  </div>
                </form>
              </section>

              <section class="master-data-page__card">
                <gl-data-table
                  [items]="employeeCompetencies()"
                  [columns]="employeeCompetencyColumns()"
                  [lazy]="false"
                  [rowKey]="'id'"
                  [title]="'competencies.assessments.currentTitle' | translate"
                >
                  <ng-template glCell="status" let-ec>
                    <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(ec.status)">{{ competencyStatusLabel(ec.status) }}</span>
                  </ng-template>
                </gl-data-table>
              </section>
            </div>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class CompetenciesPage {
  private readonly competencyService = inject(CompetencyService);
  private readonly employeeService = inject(EmployeeService);
  private readonly positionService = inject(PositionService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly types = computed(() => {
    this.translate.currentLang();
    return COMPETENCY_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`competencies.types.${t.translationKey}`) }));
  });
  protected readonly typeFieldOptions = computed<readonly FieldOption[]>(() => this.types().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly results = computed(() => {
    this.translate.currentLang();
    return COMPETENCY_ASSESSMENT_RESULTS.map((r) => ({
      value: r.value,
      label: this.translate.instant(`careerDevelopment.competencyStatuses.${r.translationKey}`),
    }));
  });
  protected readonly resultFieldOptions = computed<readonly FieldOption[]>(() => this.results().map((r) => ({ id: String(r.value), label: r.label })));
  protected readonly levels = computed(() => {
    this.translate.currentLang();
    return COMPETENCY_LEVELS.map((l) => ({ value: l.value, label: this.translate.instant(`competencies.levels.${l.translationKey}`) }));
  });
  protected readonly levelFieldOptions = computed<readonly FieldOption[]>(() => this.levels().map((l) => ({ id: String(l.value), label: l.label })));
  protected readonly badgeTone = statusBadgeTone;
  protected readonly activeTab = signal<CompetenciesTab>('catalog');
  protected readonly catalog = signal<Competency[]>([]);
  protected readonly activeCatalog = computed(() => this.catalog().filter((c) => c.isActive));
  protected readonly activeCatalogFieldOptions = computed<readonly FieldOption[]>(() => this.activeCatalog().map((c) => ({ id: c.id, label: c.name })));
  protected readonly positions = signal<Position[]>([]);
  protected readonly positionOptions = computed(() => this.positions().map((p) => ({ label: `${p.code} (${p.jobName})`, value: p.id })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: e.fullName })));
  protected readonly positionCompetencies = signal<PositionCompetency[]>([]);
  protected readonly employeeCompetencies = signal<EmployeeCompetency[]>([]);

  protected readonly catalogFilterSummary = computed(() => (this.showInactiveCatalog() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly catalogColumns = computed<DataTableColumn<Competency>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.competencyTypeLabel(row.type) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly catalogRowActions = computed<DataTableRowAction<Competency>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-power-off', label: this.translate.instant('common.deactivate'), visible: (row) => row.isActive, onClick: (row) => this.toggleCatalogActive(row) },
      { icon: 'pi pi-check-circle', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleCatalogActive(row) },
    ];
  });

  protected readonly positionCompetencyColumns = computed<DataTableColumn<PositionCompetency>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'competency', header: this.translate.instant('competencies.fields.competency'), alwaysVisible: true, cell: (row) => row.competencyName },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.competencyTypeLabel(row.competencyType) },
      { key: 'mandatory', header: this.translate.instant('competencies.positions.mandatory'), cell: (row) => this.translate.instant(row.isMandatory ? 'competencies.common.yes' : 'competencies.common.no') },
      { key: 'requiredLevel', header: this.translate.instant('competencies.fields.requiredLevel'), cell: (row) => this.competencyLevelLabel(row.requiredLevel) },
    ];
  });

  protected readonly positionCompetencyRowActions = computed<DataTableRowAction<PositionCompetency>[]>(() => {
    this.translate.currentLang();
    return [{ icon: 'pi pi-times', label: this.translate.instant('competencies.positions.remove'), severity: 'danger', onClick: (row) => this.unlink(row) }];
  });

  protected readonly employeeCompetencyColumns = computed<DataTableColumn<EmployeeCompetency>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'competency', header: this.translate.instant('competencies.fields.competency'), alwaysVisible: true, cell: (row) => row.competencyName },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'achievedLevel', header: this.translate.instant('competencies.fields.achievedLevel'), cell: (row) => (row.achievedLevel ? this.competencyLevelLabel(row.achievedLevel) : '—') },
      { key: 'lastAssessed', header: this.translate.instant('competencies.assessments.lastAssessed'), cell: (row) => (row.lastAssessedAt ? row.lastAssessedAt.substring(0, 10) : '—') },
      { key: 'expiry', header: this.translate.instant('competencies.assessments.expiry'), cell: (row) => row.expiryDate ?? '—' },
    ];
  });
  protected readonly assessments = signal<CompetencyAssessment[]>([]);
  protected readonly selectedPositionId = signal<string | null>(null);
  protected readonly selectedEmployeeId = signal<string | null>(null);
  protected readonly showInactiveCatalog = signal(false);
  protected readonly creatingCatalogEntry = signal(false);
  protected readonly recordingAssessment = signal(false);

  protected linkCompetencyIdInput: string | null = null;
  protected linkIsMandatoryInput = true;
  protected linkRequiredLevelInput = 1;

  private static readonly CATALOG_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'type', fieldType: 'select', required: true },
    { key: 'description', fieldType: 'textarea' },
  ];
  private static readonly ASSESSMENT_FIELDS: readonly FieldDefinition[] = [
    { key: 'competencyId', fieldType: 'select', required: true },
    { key: 'assessorId', fieldType: 'select', required: true },
    { key: 'assessmentDate', fieldType: 'date', required: true },
    { key: 'assessmentMethod', fieldType: 'text' },
    { key: 'score', fieldType: 'number' },
    { key: 'result', fieldType: 'select', required: true },
    { key: 'level', fieldType: 'select', required: true },
    { key: 'evidence', fieldType: 'textarea' },
    { key: 'expiryDate', fieldType: 'date' },
    { key: 'reassessmentDate', fieldType: 'date' },
  ];

  protected readonly catalogForm = buildFormGroup({ id: 'competency-catalog', fields: CompetenciesPage.CATALOG_FIELDS }, { type: '1' });
  protected readonly catalogFormState = trackFormInstanceState(this.catalogForm);

  protected readonly catalogFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'competency-catalog',
      fields: [
        { ...CompetenciesPage.CATALOG_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'e.g. VENT-MGMT' } },
        { ...CompetenciesPage.CATALOG_FIELDS[1], label: this.translate.instant('common.name'), props: { placeholder: 'e.g. Ventilator management' } },
        { ...CompetenciesPage.CATALOG_FIELDS[2], label: this.translate.instant('common.type'), props: { options: this.typeFieldOptions() } },
        { ...CompetenciesPage.CATALOG_FIELDS[3], label: this.translate.instant('competencies.catalog.description') },
      ],
    };
  });

  protected readonly assessmentForm = buildFormGroup({ id: 'competency-assessment', fields: CompetenciesPage.ASSESSMENT_FIELDS }, { result: '3', level: '1' });
  protected readonly assessmentFormState = trackFormInstanceState(this.assessmentForm);

  protected readonly assessmentFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'competency-assessment',
      fields: [
        { ...CompetenciesPage.ASSESSMENT_FIELDS[0], label: this.translate.instant('competencies.fields.competency'), props: { options: this.activeCatalogFieldOptions(), filter: true, placeholder: this.translate.instant('competencies.fields.selectCompetencyPlaceholder') } },
        { ...CompetenciesPage.ASSESSMENT_FIELDS[1], label: this.translate.instant('competencies.assessments.assessorLabel'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('competencies.assessments.selectAssessorPlaceholder') } },
        { ...CompetenciesPage.ASSESSMENT_FIELDS[2], label: this.translate.instant('competencies.assessments.assessmentDate') },
        { ...CompetenciesPage.ASSESSMENT_FIELDS[3], label: this.translate.instant('competencies.assessments.assessmentMethod') },
        { ...CompetenciesPage.ASSESSMENT_FIELDS[4], label: this.translate.instant('competencies.assessments.score') },
        { ...CompetenciesPage.ASSESSMENT_FIELDS[5], label: this.translate.instant('competencies.assessments.resultLabel'), props: { options: this.resultFieldOptions() } },
        { ...CompetenciesPage.ASSESSMENT_FIELDS[6], label: this.translate.instant('competencies.fields.level'), props: { options: this.levelFieldOptions() } },
        { ...CompetenciesPage.ASSESSMENT_FIELDS[7], label: this.translate.instant('competencies.assessments.evidence') },
        { ...CompetenciesPage.ASSESSMENT_FIELDS[8], label: this.translate.instant('competencies.assessments.expiryDate') },
        { ...CompetenciesPage.ASSESSMENT_FIELDS[9], label: this.translate.instant('competencies.assessments.reassessmentDate') },
      ],
    };
  });

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as CompetenciesTab);
    }
  }

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.positionService.list(null, null, null, null, false, 1, 200).subscribe((page) => this.positions.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadCatalog();
  }

  protected competencyTypeLabel(typeName: string): string {
    const type = COMPETENCY_TYPES.find((t) => t.name === typeName);
    return type ? this.translate.instant(`competencies.types.${type.translationKey}`) : typeName;
  }

  protected competencyStatusLabel(statusName: string): string {
    const status = COMPETENCY_ASSESSMENT_RESULTS.find((r) => r.name === statusName);
    return status ? this.translate.instant(`careerDevelopment.competencyStatuses.${status.translationKey}`) : statusName;
  }

  protected competencyLevelLabel(levelName: string): string {
    const level = COMPETENCY_LEVELS.find((l) => l.name === levelName);
    return level ? this.translate.instant(`competencies.levels.${level.translationKey}`) : levelName;
  }

  protected toggleShowInactiveCatalog(): void {
    this.showInactiveCatalog.update((value) => !value);
    this.loadCatalog();
  }

  protected createCatalogEntry(): void {
    if (this.catalogForm.invalid) {
      return;
    }

    const value = this.catalogForm.getRawValue();
    this.creatingCatalogEntry.set(true);

    this.competencyService.createCatalogEntry(value.code, value.name, value.description, Number(value.type), crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('competencies.toast.added'));
        this.creatingCatalogEntry.set(false);
        this.catalogForm.reset({ type: '1' });
        this.loadCatalog();
      },
      error: () => {
        this.toastService.error(this.translate.instant('competencies.toast.addFailed'));
        this.creatingCatalogEntry.set(false);
      },
    });
  }

  protected toggleCatalogActive(competency: Competency): void {
    const nextActive = !competency.isActive;

    this.competencyService.setCatalogEntryActive(competency.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'competencies.toast.activated' : 'competencies.toast.deactivated'));
        this.loadCatalog();
      },
      error: () => this.toastService.error(this.translate.instant('competencies.toast.updateStatusFailed')),
    });
  }

  protected onPositionChange(positionId: string | null | undefined): void {
    positionId = positionId ?? null;
    this.selectedPositionId.set(positionId);
    this.linkCompetencyIdInput = null;

    if (positionId) {
      this.loadPositionCompetencies(positionId);
    } else {
      this.positionCompetencies.set([]);
    }
  }

  protected link(): void {
    const positionId = this.selectedPositionId();

    if (!positionId || !this.linkCompetencyIdInput) {
      return;
    }

    this.competencyService
      .linkToPosition(positionId, this.linkCompetencyIdInput, this.linkIsMandatoryInput, this.linkRequiredLevelInput, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('competencies.toast.linked'));
          this.linkCompetencyIdInput = null;
          this.loadPositionCompetencies(positionId);
        },
        error: () => this.toastService.error(this.translate.instant('competencies.toast.linkFailed')),
      });
  }

  protected unlink(link: PositionCompetency): void {
    this.competencyService.unlinkFromPosition(link.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('competencies.toast.unlinked'));
        this.loadPositionCompetencies(link.positionId);
      },
      error: () => this.toastService.error(this.translate.instant('competencies.toast.unlinkFailed')),
    });
  }

  protected onEmployeeChange(employeeId: string | null | undefined): void {
    employeeId = employeeId ?? null;
    this.selectedEmployeeId.set(employeeId);

    if (employeeId) {
      this.loadEmployeeCompetencies(employeeId);
    } else {
      this.employeeCompetencies.set([]);
    }
  }

  protected recordAssessment(): void {
    if (this.assessmentForm.invalid) {
      return;
    }

    const value = this.assessmentForm.getRawValue();
    const employeeId = this.selectedEmployeeId();

    if (!employeeId || !value.competencyId || !value.assessorId) {
      return;
    }

    this.recordingAssessment.set(true);

    this.competencyService
      .recordAssessment(
        {
          employeeId,
          competencyId: value.competencyId,
          assessorId: value.assessorId,
          assessmentDate: value.assessmentDate,
          assessmentMethod: value.assessmentMethod,
          score: value.score,
          result: Number(value.result),
          level: Number(value.level),
          evidence: value.evidence,
          expiryDate: value.expiryDate,
          reassessmentDate: value.reassessmentDate,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('competencies.toast.assessmentRecorded'));
          this.recordingAssessment.set(false);
          this.assessmentForm.reset({ result: '3', level: '1' });
          this.loadEmployeeCompetencies(employeeId);
        },
        error: () => {
          this.toastService.error(this.translate.instant('competencies.toast.recordFailed'));
          this.recordingAssessment.set(false);
        },
      });
  }

  protected loadCatalog(): void {
    this.competencyService.listCatalog(this.showInactiveCatalog()).subscribe((catalog) => this.catalog.set([...catalog]));
  }

  private loadPositionCompetencies(positionId: string): void {
    this.competencyService.listPositionCompetencies(positionId).subscribe((links) => this.positionCompetencies.set([...links]));
  }

  private loadEmployeeCompetencies(employeeId: string): void {
    this.competencyService.getEmployeeCompetencies(employeeId).subscribe((competencies) => this.employeeCompetencies.set([...competencies]));
  }
}
