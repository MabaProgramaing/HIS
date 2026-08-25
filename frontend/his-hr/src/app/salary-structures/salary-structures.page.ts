import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Salary Structures</h1>

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">Job Grade</h2>
          <label class="master-data-page__field">
            Job Grade
            <select class="master-data-page__select" [(ngModel)]="selectedJobGradeIdInput" [ngModelOptions]="{ standalone: true }" (change)="onJobGradeChange()">
              <option [ngValue]="null">Select job grade...</option>
              @for (g of jobGrades(); track g.id) {
                <option [ngValue]="g.id">{{ g.code }} — {{ g.name }}</option>
              }
            </select>
          </label>
        </section>

        @if (selectedJobGradeIdInput) {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Salary Band</h2>

              <form [formGroup]="bandForm" (ngSubmit)="createBand()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Facility (blank = all facilities)
                  <select class="master-data-page__select" formControlName="facilityId">
                    <option [ngValue]="null">All facilities</option>
                    @for (f of facilities(); track f.id) {
                      <option [ngValue]="f.id">{{ f.name }}</option>
                    }
                  </select>
                </label>
                <gl-input label="Min Salary" type="number" formControlName="minSalary" [required]="true" />
                <gl-input label="Mid Salary" type="number" formControlName="midSalary" [required]="true" />
                <gl-input label="Max Salary" type="number" formControlName="maxSalary" [required]="true" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingBand()" [disabled]="bandForm.invalid" (pressed)="createBand()">Add Band</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Bands</h2>
              @if (bands().length === 0) {
                <p class="master-data-page__empty">No salary bands for this job grade yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Facility</th>
                        <th>Min</th>
                        <th>Mid</th>
                        <th>Max</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (b of bands(); track b.id) {
                        <tr [class.master-data-page__row]="true" (click)="selectBand(b)">
                          <td>{{ b.facilityName ?? 'All facilities' }}</td>
                          <td>{{ b.minSalary }}</td>
                          <td>{{ b.midSalary }}</td>
                          <td>{{ b.maxSalary }}</td>
                          <td>{{ b.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                            <gl-button variant="ghost" (pressed)="toggleBandActive(b)">
                              {{ b.isActive ? 'Deactivate' : 'Activate' }}
                            </gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        @if (selectedBandId()) {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Salary Step</h2>

              <form [formGroup]="stepForm" (ngSubmit)="createStep()" class="master-data-page__form">
                <gl-input label="Step Number" type="number" formControlName="stepNumber" [required]="true" />
                <gl-input label="Amount" type="number" formControlName="amount" [required]="true" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingStep()" [disabled]="stepForm.invalid" (pressed)="createStep()">Add Step</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Steps</h2>
              @if (steps().length === 0) {
                <p class="master-data-page__empty">No salary steps for this band yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Step</th>
                        <th>Amount</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (s of steps(); track s.id) {
                        <tr>
                          <td>{{ s.stepNumber }}</td>
                          <td>{{ s.amount }}</td>
                          <td>{{ s.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="toggleStepActive(s)">{{ s.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        <section class="master-data-page__card">
          <h2 class="master-data-page__card-title">Employee Compensation</h2>
          <label class="master-data-page__field">
            Employee
            <select class="master-data-page__select" [(ngModel)]="selectedEmployeeIdInput" [ngModelOptions]="{ standalone: true }" (change)="onEmployeeChange()">
              <option [ngValue]="null">Select employee...</option>
              @for (e of employees(); track e.id) {
                <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
              }
            </select>
          </label>

          @if (summary(); as s) {
            <p>Current Salary: {{ s.currentSalary }}</p>
            @if (s.bandMinSalary !== null) {
              <p>Band Range: {{ s.bandMinSalary }} – {{ s.bandMidSalary }} – {{ s.bandMaxSalary }}</p>
            }
            @if (s.compaRatio !== null) {
              <p>Compa-Ratio: {{ s.compaRatio }}</p>
            }
            @if (s.currentStepNumber !== null) {
              <p>Current Step: {{ s.currentStepNumber }}</p>
            }
            @if (s.nextStepNumber !== null) {
              <p>Next Step: {{ s.nextStepNumber }}</p>

              <div class="eval-page__row">
                <gl-input label="New Contract Number" [(ngModel)]="newContractNumberInput" [ngModelOptions]="{ standalone: true }" />
                <gl-button [loading]="advancingStep()" [disabled]="!newContractNumberInput" (pressed)="advanceStep()">Advance to Next Step</gl-button>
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

  protected readonly jobGrades = signal<JobGrade[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly employees = signal<Employee[]>([]);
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
          this.toastService.success('Salary band created.');
          this.bandForm.reset({ facilityId: null, minSalary: 0, midSalary: 0, maxSalary: 0 });
          this.creatingBand.set(false);
          this.loadBands();
        },
        error: () => {
          this.toastService.error('Failed to create salary band.');
          this.creatingBand.set(false);
        },
      });
  }

  protected toggleBandActive(band: SalaryBand): void {
    const nextActive = !band.isActive;

    this.salaryService.setBandActive(band.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Band activated.' : 'Band deactivated.');
        this.loadBands();
      },
      error: () => this.toastService.error('Failed to update band status.'),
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
        this.toastService.success('Salary step created.');
        this.stepForm.reset({ stepNumber: 1, amount: 0 });
        this.creatingStep.set(false);
        this.salaryService.listSteps(bandId).subscribe((steps) => this.steps.set([...steps]));
      },
      error: () => {
        this.toastService.error('Failed to create salary step.');
        this.creatingStep.set(false);
      },
    });
  }

  protected toggleStepActive(step: SalaryStep): void {
    const bandId = this.selectedBandId();
    const nextActive = !step.isActive;

    this.salaryService.setStepActive(step.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Step activated.' : 'Step deactivated.');
        if (bandId) {
          this.salaryService.listSteps(bandId).subscribe((steps) => this.steps.set([...steps]));
        }
      },
      error: () => this.toastService.error('Failed to update step status.'),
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
        this.toastService.success('Employee advanced to next step.');
        this.newContractNumberInput = '';
        this.advancingStep.set(false);
        this.salaryService.getEmployeeSummary(employeeId).subscribe((summary) => this.summary.set(summary));
      },
      error: () => {
        this.toastService.error('Failed to advance step. That contract number may already be in use.');
        this.advancingStep.set(false);
      },
    });
  }
}
