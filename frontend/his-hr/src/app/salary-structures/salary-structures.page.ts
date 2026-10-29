import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, InputComponent, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { JobGrade } from '../job-master-data/job-master-data.models';
import { JobMasterDataService } from '../job-master-data/job-master-data.service';
import { EmployeeCompensationSummary, SalaryBand, SalaryStep } from './salary-structures.models';
import { SalaryStructuresService } from './salary-structures.service';

@Component({
  selector: 'his-hr-salary-structures-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DataTableComponent,
    InputComponent,
    DynamicFormComponent,
    FormsModule,
    SelectModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'salaryStructures.title' | translate }}</h1>

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">{{ 'salaryStructures.jobGrade' | translate }}</h2>
          <label class="master-data-page__field" for="salary-job-grade">
            {{ 'salaryStructures.jobGrade' | translate }}
            <p-select
              inputId="salary-job-grade"
              [(ngModel)]="selectedJobGradeIdInput"
              [ngModelOptions]="{ standalone: true }"
              (ngModelChange)="onJobGradeChange()"
              [options]="jobGradeOptions()"
              optionLabel="label"
              optionValue="value"
              [placeholder]="'salaryStructures.selectJobGrade' | translate"
              [showClear]="true"
              fluid
            />
          </label>
        </section>

        @if (selectedJobGradeIdInput) {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'salaryStructures.newBand' | translate }}</h2>

              <form (ngSubmit)="createBand()" class="master-data-page__form">
                <pf-dynamic-form [definition]="bandDefinition()" [form]="bandForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingBand()" [disabled]="!bandFormState.valid()" (pressed)="createBand()">{{ 'salaryStructures.addBand' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="bands()"
                [columns]="bandColumns()"
                [lazy]="false"
                [clickableRows]="true"
                [rowKey]="'id'"
                [title]="'salaryStructures.bands' | translate"
                [rowActions]="bandRowActions()"
                (rowClick)="selectBand($event)"
              />
            </section>
          </div>
        }

        @if (selectedBandId()) {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'salaryStructures.newStep' | translate }}</h2>

              <form (ngSubmit)="createStep()" class="master-data-page__form">
                <pf-dynamic-form [definition]="stepDefinition()" [form]="stepForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingStep()" [disabled]="!stepFormState.valid()" (pressed)="createStep()">{{ 'salaryStructures.addStep' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="steps()"
                [columns]="stepColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'salaryStructures.steps' | translate"
                [rowActions]="stepRowActions()"
              />
            </section>
          </div>
        }

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">{{ 'salaryStructures.employeeCompensation' | translate }}</h2>
          <label class="master-data-page__field" for="salary-employee">
            {{ 'salaryStructures.employee' | translate }}
            <p-select
              inputId="salary-employee"
              [(ngModel)]="selectedEmployeeIdInput"
              [ngModelOptions]="{ standalone: true }"
              (ngModelChange)="onEmployeeChange()"
              [options]="employeeOptions()"
              optionLabel="label"
              optionValue="value"
              [placeholder]="'salaryStructures.selectEmployee' | translate"
              [showClear]="true"
              [filter]="true"
              fluid
            />
          </label>

          @if (summary(); as s) {
            <p>{{ 'salaryStructures.currentSalary' | translate }}: {{ s.currentSalary }}</p>
            @if (s.bandMinSalary !== null) {
              <p>{{ 'salaryStructures.bandRange' | translate }}: {{ s.bandMinSalary }} – {{ s.bandMidSalary }} – {{ s.bandMaxSalary }}</p>
            }
            @if (s.compaRatio !== null) {
              <p>{{ 'salaryStructures.compaRatio' | translate }}: {{ s.compaRatio }}</p>
            }
            @if (s.currentStepNumber !== null) {
              <p>{{ 'salaryStructures.currentStep' | translate }}: {{ s.currentStepNumber }}</p>
            }
            @if (s.nextStepNumber !== null) {
              <p>{{ 'salaryStructures.nextStep' | translate }}: {{ s.nextStepNumber }}</p>

              <div class="eval-page__row">
                <gl-input [label]="'salaryStructures.newContractNumber' | translate" [(ngModel)]="newContractNumberInput" [ngModelOptions]="{ standalone: true }" />
                <gl-button [loading]="advancingStep()" [disabled]="!newContractNumberInput" (pressed)="advanceStep()">{{ 'salaryStructures.advanceToNextStep' | translate }}</gl-button>
              </div>
            }
          }
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class SalaryStructuresPage {
  private readonly salaryService = inject(SalaryStructuresService);
  private readonly jobMasterDataService = inject(JobMasterDataService);
  private readonly facilityService = inject(FacilityService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly jobGrades = signal<JobGrade[]>([]);
  protected readonly jobGradeOptions = computed(() => this.jobGrades().map((g) => ({ label: `${g.code} — ${g.name}`, value: g.id })));
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly bands = signal<SalaryBand[]>([]);
  protected readonly steps = signal<SalaryStep[]>([]);

  protected readonly bandColumns = computed<DataTableColumn<SalaryBand>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'facility', header: this.translate.instant('common.facility'), alwaysVisible: true, cell: (row) => row.facilityName ?? this.translate.instant('salaryStructures.allFacilities') },
      { key: 'min', header: this.translate.instant('salaryStructures.min'), cell: (row) => String(row.minSalary) },
      { key: 'mid', header: this.translate.instant('salaryStructures.mid'), cell: (row) => String(row.midSalary) },
      { key: 'max', header: this.translate.instant('salaryStructures.max'), cell: (row) => String(row.maxSalary) },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant(row.isActive ? 'common.active' : 'common.inactive'), tone: (row) => (row.isActive ? 'success' : 'neutral') },
    ];
  });

  protected readonly bandRowActions = computed<DataTableRowAction<SalaryBand>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-check-circle', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleBandActive(row) },
      { icon: 'pi pi-ban', label: this.translate.instant('common.deactivate'), severity: 'danger', visible: (row) => row.isActive, onClick: (row) => this.toggleBandActive(row) },
    ];
  });

  protected readonly stepColumns = computed<DataTableColumn<SalaryStep>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'step', header: this.translate.instant('salaryStructures.step'), alwaysVisible: true, cell: (row) => String(row.stepNumber) },
      { key: 'amount', header: this.translate.instant('salaryStructures.amount'), cell: (row) => String(row.amount) },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant(row.isActive ? 'common.active' : 'common.inactive'), tone: (row) => (row.isActive ? 'success' : 'neutral') },
    ];
  });

  protected readonly stepRowActions = computed<DataTableRowAction<SalaryStep>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-check-circle', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleStepActive(row) },
      { icon: 'pi pi-ban', label: this.translate.instant('common.deactivate'), severity: 'danger', visible: (row) => row.isActive, onClick: (row) => this.toggleStepActive(row) },
    ];
  });
  protected readonly selectedBandId = signal<string | null>(null);
  protected readonly creatingBand = signal(false);
  protected readonly creatingStep = signal(false);
  protected readonly summary = signal<EmployeeCompensationSummary | null>(null);
  protected readonly advancingStep = signal(false);

  protected selectedJobGradeIdInput: string | null = null;
  protected selectedEmployeeIdInput: string | null = null;
  protected newContractNumberInput = '';

  private static readonly BAND_FIELDS: readonly FieldDefinition[] = [
    { key: 'facilityId', fieldType: 'select' },
    { key: 'minSalary', fieldType: 'number', required: true },
    { key: 'midSalary', fieldType: 'number', required: true },
    { key: 'maxSalary', fieldType: 'number', required: true },
  ];
  private static readonly STEP_FIELDS: readonly FieldDefinition[] = [
    { key: 'stepNumber', fieldType: 'number', required: true },
    { key: 'amount', fieldType: 'number', required: true },
  ];

  protected readonly bandForm = buildFormGroup({ id: 'salary-band', fields: SalaryStructuresPage.BAND_FIELDS }, { minSalary: 0, midSalary: 0, maxSalary: 0 });
  protected readonly bandFormState = trackFormInstanceState(this.bandForm);

  protected readonly bandDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'salary-band',
      fields: [
        { ...SalaryStructuresPage.BAND_FIELDS[0], label: this.translate.instant('salaryStructures.facilityBlankAllFacilities'), props: { options: this.facilityFieldOptions(), showClear: true, placeholder: this.translate.instant('salaryStructures.allFacilities') } },
        { ...SalaryStructuresPage.BAND_FIELDS[1], label: this.translate.instant('salaryStructures.minSalary') },
        { ...SalaryStructuresPage.BAND_FIELDS[2], label: this.translate.instant('salaryStructures.midSalary') },
        { ...SalaryStructuresPage.BAND_FIELDS[3], label: this.translate.instant('salaryStructures.maxSalary') },
      ],
    };
  });

  protected readonly stepForm = buildFormGroup({ id: 'salary-step', fields: SalaryStructuresPage.STEP_FIELDS }, { stepNumber: 1, amount: 0 });
  protected readonly stepFormState = trackFormInstanceState(this.stepForm);

  protected readonly stepDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'salary-step',
      fields: [
        { ...SalaryStructuresPage.STEP_FIELDS[0], label: this.translate.instant('salaryStructures.stepNumber') },
        { ...SalaryStructuresPage.STEP_FIELDS[1], label: this.translate.instant('salaryStructures.amount') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.jobMasterDataService.listJobGrades(false).subscribe((grades) => this.jobGrades.set([...grades]));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
  }

  protected onJobGradeChange(): void {
    this.selectedBandId.set(null);
    this.steps.set([]);
    this.loadBands();
  }

  private loadBands(): void {
    if (!this.selectedJobGradeIdInput) {
      this.bands.set([]);
      return;
    }

    this.salaryService.listBands(this.selectedJobGradeIdInput, null, null, 1, 50).subscribe((page) => this.bands.set([...page.items]));
  }

  protected createBand(): void {
    if (this.bandForm.invalid || !this.selectedJobGradeIdInput) {
      return;
    }

    const value = this.bandForm.getRawValue();
    this.creatingBand.set(true);

    this.salaryService
      .createBand({ jobGradeId: this.selectedJobGradeIdInput, facilityId: value.facilityId, minSalary: value.minSalary, midSalary: value.midSalary, maxSalary: value.maxSalary }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('salaryStructures.toast.bandCreated'));
          this.bandForm.reset({ facilityId: null, minSalary: 0, midSalary: 0, maxSalary: 0 });
          this.creatingBand.set(false);
          this.loadBands();
        },
        error: () => {
          this.toastService.error(this.translate.instant('salaryStructures.toast.bandCreateFailed'));
          this.creatingBand.set(false);
        },
      });
  }

  protected toggleBandActive(band: SalaryBand): void {
    const nextActive = !band.isActive;

    this.salaryService.setBandActive(band.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'salaryStructures.toast.bandActivated' : 'salaryStructures.toast.bandDeactivated'));
        this.loadBands();
      },
      error: () => this.toastService.error(this.translate.instant('salaryStructures.toast.bandStatusFailed')),
    });
  }

  protected selectBand(band: SalaryBand): void {
    this.selectedBandId.set(band.id);
    this.salaryService.listSteps(band.id).subscribe((steps) => this.steps.set([...steps]));
  }

  protected createStep(): void {
    const bandId = this.selectedBandId();

    if (this.stepForm.invalid || !bandId) {
      return;
    }

    const value = this.stepForm.getRawValue();
    this.creatingStep.set(true);

    this.salaryService.createStep({ salaryBandId: bandId, stepNumber: value.stepNumber, amount: value.amount }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('salaryStructures.toast.stepCreated'));
        this.stepForm.reset({ stepNumber: 1, amount: 0 });
        this.creatingStep.set(false);
        this.salaryService.listSteps(bandId).subscribe((steps) => this.steps.set([...steps]));
      },
      error: () => {
        this.toastService.error(this.translate.instant('salaryStructures.toast.stepCreateFailed'));
        this.creatingStep.set(false);
      },
    });
  }

  protected toggleStepActive(step: SalaryStep): void {
    const bandId = this.selectedBandId();
    const nextActive = !step.isActive;

    this.salaryService.setStepActive(step.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'salaryStructures.toast.stepActivated' : 'salaryStructures.toast.stepDeactivated'));
        if (bandId) {
          this.salaryService.listSteps(bandId).subscribe((steps) => this.steps.set([...steps]));
        }
      },
      error: () => this.toastService.error(this.translate.instant('salaryStructures.toast.stepStatusFailed')),
    });
  }

  protected onEmployeeChange(): void {
    this.summary.set(null);
    this.newContractNumberInput = '';

    if (this.selectedEmployeeIdInput) {
      this.salaryService.getEmployeeSummary(this.selectedEmployeeIdInput).subscribe((summary) => this.summary.set(summary));
    }
  }

  protected advanceStep(): void {
    if (!this.selectedEmployeeIdInput || !this.newContractNumberInput) {
      return;
    }

    const employeeId = this.selectedEmployeeIdInput;
    this.advancingStep.set(true);

    this.salaryService.advanceStep(employeeId, this.newContractNumberInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('salaryStructures.toast.advanced'));
        this.newContractNumberInput = '';
        this.advancingStep.set(false);
        this.salaryService.getEmployeeSummary(employeeId).subscribe((summary) => this.summary.set(summary));
      },
      error: () => {
        this.toastService.error(this.translate.instant('salaryStructures.toast.advanceFailed'));
        this.advancingStep.set(false);
      },
    });
  }
}
