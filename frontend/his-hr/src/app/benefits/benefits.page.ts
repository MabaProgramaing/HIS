import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EmployeeDependent } from '../employee-dependents/employee-dependents.models';
import { EmployeeDependentService } from '../employee-dependents/employee-dependents.service';
import { BENEFIT_PLAN_TYPES, BenefitEnrollment, BenefitPlan } from './benefits.models';
import { BenefitsService } from './benefits.service';

type BenefitsTab = 'plans' | 'enrollments';

@Component({
  selector: 'his-hr-benefits-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Benefits</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'plans'" (click)="activeTab.set('plans')">
            Plans
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'enrollments'"
            (click)="activeTab.set('enrollments')"
          >
            Enrollments
          </button>
        </div>

        @if (activeTab() === 'plans') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Benefit Plan</h2>

              <form [formGroup]="planForm" (ngSubmit)="createPlan()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" />
                <gl-input label="Name" formControlName="name" [required]="true" />
                <label class="master-data-page__field">
                  Plan Type
                  <select class="master-data-page__select" formControlName="planType">
                    @for (t of planTypes; track t.value) {
                      <option [ngValue]="t.value">{{ t.label }}</option>
                    }
                  </select>
                </label>
                <div class="eval-page__row">
                  <gl-input label="Employer Cost" type="number" formControlName="employerCost" [required]="true" />
                  <gl-input label="Employee Cost" type="number" formControlName="employeeCost" [required]="true" />
                </div>
                <gl-input label="Description" formControlName="description" placeholder="optional" />
                <label class="master-data-page__toggle">
                  <input type="checkbox" formControlName="allowsDependents" />
                  Allows dependents
                </label>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingPlan()" [disabled]="planForm.invalid" (pressed)="createPlan()">Add Plan</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Plans</h2>
              @if (plans().length === 0) {
                <p class="master-data-page__empty">No benefit plans yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Code</th>
                        <th>Name</th>
                        <th>Type</th>
                        <th>Employer Cost</th>
                        <th>Employee Cost</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (p of plans(); track p.id) {
                        <tr>
                          <td class="master-data-page__code">{{ p.code }}</td>
                          <td>{{ p.name }}</td>
                          <td>{{ p.planType }}</td>
                          <td>{{ p.employerCost }}</td>
                          <td>{{ p.employeeCost }}</td>
                          <td>{{ p.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="togglePlanActive(p)">{{ p.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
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

        @if (activeTab() === 'enrollments') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Employee</h2>
            <label class="master-data-page__field">
              Employee
              <select class="master-data-page__select" [(ngModel)]="selectedEmployeeIdInput" [ngModelOptions]="{ standalone: true }" (change)="onEmployeeChange()">
                <option [ngValue]="null">Select employee...</option>
                @for (e of employees(); track e.id) {
                  <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                }
              </select>
            </label>
          </section>

          @if (selectedEmployeeIdInput) {
            <div class="master-data-page__grid">
              <section class="master-data-page__card">
                <h2 class="master-data-page__card-title">New Enrollment</h2>

                <form [formGroup]="enrollForm" (ngSubmit)="enroll()" class="master-data-page__form">
                  <label class="master-data-page__field">
                    Benefit Plan <span aria-hidden="true">*</span>
                    <select class="master-data-page__select" formControlName="benefitPlanId">
                      <option [ngValue]="null">Select plan...</option>
                      @for (p of plans(); track p.id) {
                        <option [ngValue]="p.id">{{ p.code }} — {{ p.name }}</option>
                      }
                    </select>
                  </label>
                  <label class="master-data-page__field">
                    Dependent (optional)
                    <select class="master-data-page__select" formControlName="dependentId">
                      <option [ngValue]="null">None</option>
                      @for (d of dependents(); track d.id) {
                        <option [ngValue]="d.id">{{ d.fullName }} ({{ d.relationship }})</option>
                      }
                    </select>
                  </label>
                  <gl-input label="Effective From" type="text" placeholder="YYYY-MM-DD" formControlName="effectiveFrom" [required]="true" />
                  <div class="eval-page__row">
                    <gl-input label="Employer Cost Override" type="number" formControlName="employerCostOverride" placeholder="optional" />
                    <gl-input label="Employee Cost Override" type="number" formControlName="employeeCostOverride" placeholder="optional" />
                  </div>
                  <div class="master-data-page__form-actions">
                    <gl-button [loading]="enrolling()" [disabled]="enrollForm.invalid" (pressed)="enroll()">Enroll</gl-button>
                  </div>
                </form>
              </section>

              <section class="master-data-page__card">
                <h2 class="master-data-page__card-title">Enrollments</h2>
                @if (enrollments().length === 0) {
                  <p class="master-data-page__empty">No benefit enrollments for this employee yet.</p>
                } @else {
                  <div class="master-data-page__table-wrap">
                    <table class="master-data-page__table">
                      <thead>
                        <tr>
                          <th>Plan</th>
                          <th>Dependent</th>
                          <th>Effective</th>
                          <th>Status</th>
                          <th class="master-data-page__actions-col">Actions</th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (e of enrollments(); track e.id) {
                          <tr>
                            <td>{{ e.benefitPlanName }}</td>
                            <td>{{ e.dependentName ?? '—' }}</td>
                            <td>{{ e.effectiveFrom }}@if (e.effectiveTo) { – {{ e.effectiveTo }} }</td>
                            <td>{{ e.status }}</td>
                            <td class="master-data-page__actions-col">
                              @if (e.status === 'Active') {
                                <gl-button variant="ghost" (pressed)="startTerminate(e)">Terminate</gl-button>
                                <gl-button variant="ghost" (pressed)="cancelEnrollment(e)">Cancel</gl-button>
                              }
                            </td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }

                @if (terminatingEnrollment(); as t) {
                  <div class="master-data-page__form">
                    <div class="master-data-page__card-title">Terminate {{ t.benefitPlanName }}</div>
                    <div class="eval-page__row">
                      <gl-input label="Effective To" type="text" placeholder="YYYY-MM-DD" [(ngModel)]="terminateEffectiveToInput" [ngModelOptions]="{ standalone: true }" />
                      <gl-input label="Reason" [(ngModel)]="terminateReasonInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                    </div>
                    <div class="master-data-page__form-actions">
                      <gl-button variant="secondary" (pressed)="terminatingEnrollment.set(null)">Cancel</gl-button>
                      <gl-button variant="danger" [disabled]="!terminateEffectiveToInput" [loading]="terminating()" (pressed)="confirmTerminate()">Confirm Termination</gl-button>
                    </div>
                  </div>
                }
              </section>
            </div>
          }
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class BenefitsPage {
  private readonly benefitsService = inject(BenefitsService);
  private readonly employeeService = inject(EmployeeService);
  private readonly dependentService = inject(EmployeeDependentService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly activeTab = signal<BenefitsTab>('plans');
  protected readonly planTypes = BENEFIT_PLAN_TYPES;

  protected readonly plans = signal<BenefitPlan[]>([]);
  protected readonly creatingPlan = signal(false);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly dependents = signal<EmployeeDependent[]>([]);
  protected readonly enrollments = signal<BenefitEnrollment[]>([]);
  protected readonly enrolling = signal(false);

  protected selectedEmployeeIdInput: string | null = null;

  protected readonly terminatingEnrollment = signal<BenefitEnrollment | null>(null);
  protected readonly terminating = signal(false);
  protected terminateEffectiveToInput = '';
  protected terminateReasonInput = '';

  protected readonly planForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    planType: [0],
    employerCost: [0, Validators.required],
    employeeCost: [0, Validators.required],
    description: [''],
    allowsDependents: [false],
  });

  protected readonly enrollForm = this.formBuilder.nonNullable.group({
    benefitPlanId: [null as string | null, Validators.required],
    dependentId: [null as string | null],
    effectiveFrom: ['', Validators.required],
    employerCostOverride: [null as number | null],
    employeeCostOverride: [null as number | null],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadPlans();
  }

  protected createPlan(): void {
    if (this.planForm.invalid) {
      return;
    }

    const value = this.planForm.getRawValue();
    this.creatingPlan.set(true);

    this.benefitsService.createPlan({ ...value, description: value.description || null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Benefit plan created.');
        this.planForm.reset({ planType: 0, employerCost: 0, employeeCost: 0, description: '', allowsDependents: false });
        this.creatingPlan.set(false);
        this.loadPlans();
      },
      error: () => {
        this.toastService.error('Failed to create benefit plan.');
        this.creatingPlan.set(false);
      },
    });
  }

  protected togglePlanActive(plan: BenefitPlan): void {
    const nextActive = !plan.isActive;

    this.benefitsService.setPlanActive(plan.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Plan activated.' : 'Plan deactivated.');
        this.loadPlans();
      },
      error: () => this.toastService.error('Failed to update plan status.'),
    });
  }

  private loadPlans(): void {
    this.benefitsService.listPlans(null, null, 1, 200).subscribe((page) => this.plans.set([...page.items]));
  }

  protected onEmployeeChange(): void {
    this.enrollments.set([]);
    this.dependents.set([]);

    if (this.selectedEmployeeIdInput) {
      this.dependentService.list(this.selectedEmployeeIdInput).subscribe((dependents) => this.dependents.set([...dependents]));
      this.loadEnrollments();
    }
  }

  private loadEnrollments(): void {
    if (this.selectedEmployeeIdInput) {
      this.benefitsService.listEnrollments(this.selectedEmployeeIdInput, null).subscribe((page) => this.enrollments.set([...page.items]));
    }
  }

  protected enroll(): void {
    if (this.enrollForm.invalid || !this.selectedEmployeeIdInput) {
      return;
    }

    const value = this.enrollForm.getRawValue();

    if (!value.benefitPlanId) {
      return;
    }

    this.enrolling.set(true);

    this.benefitsService
      .enroll(
        {
          employeeId: this.selectedEmployeeIdInput,
          benefitPlanId: value.benefitPlanId,
          dependentId: value.dependentId,
          effectiveFrom: value.effectiveFrom,
          employerCostOverride: value.employerCostOverride,
          employeeCostOverride: value.employeeCostOverride,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Employee enrolled.');
          this.enrollForm.reset({ dependentId: null, employerCostOverride: null, employeeCostOverride: null });
          this.enrolling.set(false);
          this.loadEnrollments();
        },
        error: () => {
          this.toastService.error('Failed to enroll employee.');
          this.enrolling.set(false);
        },
      });
  }

  protected startTerminate(enrollment: BenefitEnrollment): void {
    this.terminatingEnrollment.set(enrollment);
    this.terminateEffectiveToInput = '';
    this.terminateReasonInput = '';
  }

  protected confirmTerminate(): void {
    const enrollment = this.terminatingEnrollment();

    if (!enrollment || !this.terminateEffectiveToInput) {
      return;
    }

    this.terminating.set(true);

    this.benefitsService.terminateEnrollment(enrollment.id, this.terminateEffectiveToInput, this.terminateReasonInput || null).subscribe({
      next: () => {
        this.toastService.success('Enrollment terminated.');
        this.terminatingEnrollment.set(null);
        this.terminating.set(false);
        this.loadEnrollments();
      },
      error: () => {
        this.toastService.error('Failed to terminate enrollment.');
        this.terminating.set(false);
      },
    });
  }

  protected cancelEnrollment(enrollment: BenefitEnrollment): void {
    this.benefitsService.cancelEnrollment(enrollment.id, null).subscribe({
      next: () => {
        this.toastService.success('Enrollment cancelled.');
        this.loadEnrollments();
      },
      error: () => this.toastService.error('Failed to cancel enrollment.'),
    });
  }
}
