import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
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
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    SelectModule,
    TableModule,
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

              <form [formGroup]="bandForm" (ngSubmit)="createBand()" class="master-data-page__form">
                <label class="master-data-page__field" for="band-facility">
                  {{ 'salaryStructures.facilityBlankAllFacilities' | translate }}
                  <p-select
                    inputId="band-facility"
                    formControlName="facilityId"
                    [options]="facilities()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'salaryStructures.allFacilities' | translate"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <gl-input [label]="'salaryStructures.minSalary' | translate" type="number" formControlName="minSalary" [required]="true" />
                <gl-input [label]="'salaryStructures.midSalary' | translate" type="number" formControlName="midSalary" [required]="true" />
                <gl-input [label]="'salaryStructures.maxSalary' | translate" type="number" formControlName="maxSalary" [required]="true" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingBand()" [disabled]="bandForm.invalid" (pressed)="createBand()">{{ 'salaryStructures.addBand' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'salaryStructures.bands' | translate }}</h2>
              <p-table [value]="bands()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.facility' | translate }}</th>
                    <th>{{ 'salaryStructures.min' | translate }}</th>
                    <th>{{ 'salaryStructures.mid' | translate }}</th>
                    <th>{{ 'salaryStructures.max' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-b>
                  <tr class="master-data-page__row" (click)="selectBand(b)">
                    <td>{{ b.facilityName ?? ('salaryStructures.allFacilities' | translate) }}</td>
                    <td>{{ b.minSalary }}</td>
                    <td>{{ b.midSalary }}</td>
                    <td>{{ b.maxSalary }}</td>
                    <td><p-tag [severity]="b.isActive ? 'success' : 'secondary'" [value]="(b.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                      <gl-button variant="ghost" (pressed)="toggleBandActive(b)">
                        {{ (b.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                      </gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="6" class="master-data-page__empty">{{ 'salaryStructures.noBands' | translate }}</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }

        @if (selectedBandId()) {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'salaryStructures.newStep' | translate }}</h2>

              <form [formGroup]="stepForm" (ngSubmit)="createStep()" class="master-data-page__form">
                <gl-input [label]="'salaryStructures.stepNumber' | translate" type="number" formControlName="stepNumber" [required]="true" />
                <gl-input [label]="'salaryStructures.amount' | translate" type="number" formControlName="amount" [required]="true" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingStep()" [disabled]="stepForm.invalid" (pressed)="createStep()">{{ 'salaryStructures.addStep' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'salaryStructures.steps' | translate }}</h2>
              <p-table [value]="steps()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'salaryStructures.step' | translate }}</th>
                    <th>{{ 'salaryStructures.amount' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-s>
                  <tr>
                    <td>{{ s.stepNumber }}</td>
                    <td>{{ s.amount }}</td>
                    <td><p-tag [severity]="s.isActive ? 'success' : 'secondary'" [value]="(s.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleStepActive(s)">{{ (s.isActive ? 'common.deactivate' : 'common.activate') | translate }}</gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="4" class="master-data-page__empty">{{ 'salaryStructures.noSteps' | translate }}</td></tr>
                </ng-template>
              </p-table>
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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly jobGrades = signal<JobGrade[]>([]);
  protected readonly jobGradeOptions = computed(() => this.jobGrades().map((g) => ({ label: `${g.code} — ${g.name}`, value: g.id })));
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly bands = signal<SalaryBand[]>([]);
  protected readonly steps = signal<SalaryStep[]>([]);
  protected readonly selectedBandId = signal<string | null>(null);
  protected readonly creatingBand = signal(false);
  protected readonly creatingStep = signal(false);
  protected readonly summary = signal<EmployeeCompensationSummary | null>(null);
  protected readonly advancingStep = signal(false);

  protected selectedJobGradeIdInput: string | null = null;
  protected selectedEmployeeIdInput: string | null = null;
  protected newContractNumberInput = '';

  protected readonly bandForm = this.formBuilder.nonNullable.group({
    facilityId: [null as string | null],
    minSalary: [0, Validators.required],
    midSalary: [0, Validators.required],
    maxSalary: [0, Validators.required],
  });

  protected readonly stepForm = this.formBuilder.nonNullable.group({
    stepNumber: [1, Validators.required],
    amount: [0, Validators.required],
  });

  constructor() {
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
