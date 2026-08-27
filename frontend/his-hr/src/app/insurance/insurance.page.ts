import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EmployeeDependent } from '../employee-dependents/employee-dependents.models';
import { EmployeeDependentService } from '../employee-dependents/employee-dependents.service';
import { INSURANCE_COVERAGE_TYPES, InsuranceEnrollment, InsurancePlan, InsuranceProvider } from './insurance.models';
import { InsuranceService } from './insurance.service';

type InsuranceTab = 'providers' | 'plans' | 'enrollments';
type EnrollmentActionType = 'approve' | 'reject' | 'terminate';

@Component({
  selector: 'his-hr-insurance-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Insurance</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'providers'" (click)="activeTab.set('providers')">
            Providers
          </button>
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

        @if (activeTab() === 'providers') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Provider</h2>
              <form [formGroup]="providerForm" (ngSubmit)="createProvider()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" />
                <gl-input label="Name" formControlName="name" [required]="true" />
                <gl-input label="Contact Info" formControlName="contactInfo" placeholder="optional" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingProvider()" [disabled]="providerForm.invalid" (pressed)="createProvider()">Add Provider</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Providers</h2>
              @if (providers().length === 0) {
                <p class="master-data-page__empty">No insurance providers yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Code</th>
                        <th>Name</th>
                        <th>Contact</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (p of providers(); track p.id) {
                        <tr>
                          <td class="master-data-page__code">{{ p.code }}</td>
                          <td>{{ p.name }}</td>
                          <td>{{ p.contactInfo ?? '—' }}</td>
                          <td>{{ p.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="toggleProviderActive(p)">{{ p.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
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

        @if (activeTab() === 'plans') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Plan</h2>
              <form [formGroup]="planForm" (ngSubmit)="createPlan()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Provider <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="insuranceProviderId">
                    <option [ngValue]="null">Select provider...</option>
                    @for (p of providers(); track p.id) {
                      <option [ngValue]="p.id">{{ p.name }}</option>
                    }
                  </select>
                </label>
                <gl-input label="Code" formControlName="code" [required]="true" />
                <gl-input label="Name" formControlName="name" [required]="true" />
                <label class="master-data-page__field">
                  Coverage Type
                  <select class="master-data-page__select" formControlName="coverageType">
                    @for (t of coverageTypes; track t.value) {
                      <option [ngValue]="t.value">{{ t.label }}</option>
                    }
                  </select>
                </label>
                <div class="eval-page__row">
                  <gl-input label="Default Employee Contribution" type="number" formControlName="defaultEmployeeContribution" [required]="true" />
                  <gl-input label="Default Employer Contribution" type="number" formControlName="defaultEmployerContribution" [required]="true" />
                </div>
                <gl-input label="Coverage Details" formControlName="coverageDetails" placeholder="optional" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingPlan()" [disabled]="planForm.invalid" (pressed)="createPlan()">Add Plan</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Plans</h2>
              @if (plans().length === 0) {
                <p class="master-data-page__empty">No insurance plans yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Code</th>
                        <th>Name</th>
                        <th>Provider</th>
                        <th>Coverage</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (p of plans(); track p.id) {
                        <tr>
                          <td class="master-data-page__code">{{ p.code }}</td>
                          <td>{{ p.name }}</td>
                          <td>{{ p.providerName }}</td>
                          <td>{{ p.coverageType }}</td>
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
                    Insurance Plan <span aria-hidden="true">*</span>
                    <select class="master-data-page__select" formControlName="insurancePlanId">
                      <option [ngValue]="null">Select plan...</option>
                      @for (p of plans(); track p.id) {
                        <option [ngValue]="p.id">{{ p.providerName }} — {{ p.name }}</option>
                      }
                    </select>
                  </label>
                  <gl-input label="Start Date" type="date" placeholder="YYYY-MM-DD" formControlName="startDate" [required]="true" />
                  <div class="eval-page__row">
                    <gl-input label="Employee Contribution" type="number" formControlName="employeeContribution" [required]="true" />
                    <gl-input label="Employer Contribution" type="number" formControlName="employerContribution" [required]="true" />
                  </div>

                  @if (dependents().length > 0) {
                    <div class="master-data-page__field">
                      Dependents to Cover
                      @for (d of dependents(); track d.id) {
                        <label class="master-data-page__toggle">
                          <input type="checkbox" [checked]="isDependentSelected(d.id)" (change)="toggleDependentSelected(d.id)" />
                          {{ d.fullName }} ({{ d.relationship }})
                        </label>
                      }
                    </div>
                  }

                  <div class="master-data-page__form-actions">
                    <gl-button [loading]="enrolling()" [disabled]="enrollForm.invalid" (pressed)="enroll()">Enroll</gl-button>
                  </div>
                </form>
              </section>

              <section class="master-data-page__card">
                <h2 class="master-data-page__card-title">Enrollments</h2>
                @if (enrollments().length === 0) {
                  <p class="master-data-page__empty">No insurance enrollments for this employee yet.</p>
                } @else {
                  <div class="master-data-page__table-wrap">
                    <table class="master-data-page__table">
                      <thead>
                        <tr>
                          <th>Plan</th>
                          <th>Coverage</th>
                          <th>Start</th>
                          <th>Card</th>
                          <th>Dependents</th>
                          <th>Status</th>
                          <th class="master-data-page__actions-col">Actions</th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (e of enrollments(); track e.id) {
                          <tr>
                            <td>{{ e.planName }}</td>
                            <td>{{ e.coverageType }}</td>
                            <td>{{ e.startDate }}</td>
                            <td>{{ e.cardNumber ?? '—' }}</td>
                            <td>{{ e.dependentNames.length > 0 ? e.dependentNames.join(', ') : '—' }}</td>
                            <td>{{ e.status }}</td>
                            <td class="master-data-page__actions-col">
                              @if (e.status === 'PendingApproval') {
                                <gl-button variant="ghost" (pressed)="startAction(e, 'approve')">Approve</gl-button>
                                <gl-button variant="ghost" (pressed)="startAction(e, 'reject')">Reject</gl-button>
                              }
                              @if (e.status === 'Approved') {
                                <gl-button variant="ghost" (pressed)="startAction(e, 'terminate')">Terminate</gl-button>
                              }
                            </td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }

                @if (actingEnrollment(); as e) {
                  <div class="master-data-page__form">
                    @if (actingType() === 'approve') {
                      <div class="master-data-page__card-title">Approve {{ e.planName }}</div>
                      <div class="eval-page__row">
                        <label class="master-data-page__field">
                          Approving As <span aria-hidden="true">*</span>
                          <select class="master-data-page__select" [(ngModel)]="approverIdInput" [ngModelOptions]="{ standalone: true }">
                            <option [ngValue]="null">Select employee...</option>
                            @for (emp of employees(); track emp.id) {
                              <option [ngValue]="emp.id">{{ emp.fullName }}</option>
                            }
                          </select>
                        </label>
                        <gl-input label="Card Number" [(ngModel)]="cardNumberInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                      </div>
                      <div class="master-data-page__form-actions">
                        <gl-button variant="secondary" (pressed)="cancelAction()">Cancel</gl-button>
                        <gl-button [disabled]="!approverIdInput" [loading]="actionLoading()" (pressed)="confirmApprove()">Confirm Approval</gl-button>
                      </div>
                    }
                    @if (actingType() === 'reject') {
                      <div class="master-data-page__card-title">Reject {{ e.planName }}</div>
                      <gl-input label="Reason" [(ngModel)]="rejectReasonInput" [ngModelOptions]="{ standalone: true }" [required]="true" />
                      <div class="master-data-page__form-actions">
                        <gl-button variant="secondary" (pressed)="cancelAction()">Cancel</gl-button>
                        <gl-button variant="danger" [disabled]="!rejectReasonInput" [loading]="actionLoading()" (pressed)="confirmReject()">Confirm Rejection</gl-button>
                      </div>
                    }
                    @if (actingType() === 'terminate') {
                      <div class="master-data-page__card-title">Terminate {{ e.planName }}</div>
                      <div class="eval-page__row">
                        <gl-input label="End Date" type="date" placeholder="YYYY-MM-DD" [(ngModel)]="terminateEndDateInput" [ngModelOptions]="{ standalone: true }" />
                        <gl-input label="Reason" [(ngModel)]="terminateReasonInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                      </div>
                      <div class="master-data-page__form-actions">
                        <gl-button variant="secondary" (pressed)="cancelAction()">Cancel</gl-button>
                        <gl-button variant="danger" [disabled]="!terminateEndDateInput" [loading]="actionLoading()" (pressed)="confirmTerminate()">Confirm Termination</gl-button>
                      </div>
                    }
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
export class InsurancePage {
  private readonly insuranceService = inject(InsuranceService);
  private readonly employeeService = inject(EmployeeService);
  private readonly dependentService = inject(EmployeeDependentService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly activeTab = signal<InsuranceTab>('providers');
  protected readonly coverageTypes = INSURANCE_COVERAGE_TYPES;

  protected readonly providers = signal<InsuranceProvider[]>([]);
  protected readonly creatingProvider = signal(false);

  protected readonly plans = signal<InsurancePlan[]>([]);
  protected readonly creatingPlan = signal(false);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly dependents = signal<EmployeeDependent[]>([]);
  protected readonly enrollments = signal<InsuranceEnrollment[]>([]);
  protected readonly enrolling = signal(false);

  protected selectedEmployeeIdInput: string | null = null;
  protected selectedDependentIds: string[] = [];

  protected readonly actingEnrollment = signal<InsuranceEnrollment | null>(null);
  protected readonly actingType = signal<EnrollmentActionType | null>(null);
  protected readonly actionLoading = signal(false);
  protected approverIdInput: string | null = null;
  protected cardNumberInput = '';
  protected rejectReasonInput = '';
  protected terminateEndDateInput = '';
  protected terminateReasonInput = '';

  protected readonly providerForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    contactInfo: [''],
  });

  protected readonly planForm = this.formBuilder.nonNullable.group({
    insuranceProviderId: [null as string | null, Validators.required],
    code: ['', Validators.required],
    name: ['', Validators.required],
    coverageType: [0],
    defaultEmployeeContribution: [0, Validators.required],
    defaultEmployerContribution: [0, Validators.required],
    coverageDetails: [''],
  });

  protected readonly enrollForm = this.formBuilder.nonNullable.group({
    insurancePlanId: [null as string | null, Validators.required],
    startDate: ['', Validators.required],
    employeeContribution: [0, Validators.required],
    employerContribution: [0, Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadProviders();
    this.loadPlans();
  }

  protected createProvider(): void {
    if (this.providerForm.invalid) {
      return;
    }

    const value = this.providerForm.getRawValue();
    this.creatingProvider.set(true);

    this.insuranceService.createProvider({ ...value, contactInfo: value.contactInfo || null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Insurance provider created.');
        this.providerForm.reset({ contactInfo: '' });
        this.creatingProvider.set(false);
        this.loadProviders();
      },
      error: () => {
        this.toastService.error('Failed to create insurance provider.');
        this.creatingProvider.set(false);
      },
    });
  }

  protected toggleProviderActive(provider: InsuranceProvider): void {
    const nextActive = !provider.isActive;

    this.insuranceService.setProviderActive(provider.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Provider activated.' : 'Provider deactivated.');
        this.loadProviders();
      },
      error: () => this.toastService.error('Failed to update provider status.'),
    });
  }

  private loadProviders(): void {
    this.insuranceService.listProviders(null).subscribe((providers) => this.providers.set([...providers]));
  }

  protected createPlan(): void {
    if (this.planForm.invalid) {
      return;
    }

    const value = this.planForm.getRawValue();

    if (!value.insuranceProviderId) {
      return;
    }

    this.creatingPlan.set(true);

    this.insuranceService
      .createPlan({ ...value, insuranceProviderId: value.insuranceProviderId, coverageDetails: value.coverageDetails || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success('Insurance plan created.');
          this.planForm.reset({ coverageType: 0, defaultEmployeeContribution: 0, defaultEmployerContribution: 0, coverageDetails: '' });
          this.creatingPlan.set(false);
          this.loadPlans();
        },
        error: () => {
          this.toastService.error('Failed to create insurance plan.');
          this.creatingPlan.set(false);
        },
      });
  }

  protected togglePlanActive(plan: InsurancePlan): void {
    const nextActive = !plan.isActive;

    this.insuranceService.setPlanActive(plan.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Plan activated.' : 'Plan deactivated.');
        this.loadPlans();
      },
      error: () => this.toastService.error('Failed to update plan status.'),
    });
  }

  private loadPlans(): void {
    this.insuranceService.listPlans(null, null, null).subscribe((plans) => this.plans.set([...plans]));
  }

  protected onEmployeeChange(): void {
    this.enrollments.set([]);
    this.dependents.set([]);
    this.selectedDependentIds = [];
    this.cancelAction();

    if (this.selectedEmployeeIdInput) {
      this.dependentService.list(this.selectedEmployeeIdInput).subscribe((dependents) => this.dependents.set([...dependents]));
      this.loadEnrollments();
    }
  }

  private loadEnrollments(): void {
    if (this.selectedEmployeeIdInput) {
      this.insuranceService.listEnrollments(this.selectedEmployeeIdInput, null).subscribe((page) => this.enrollments.set([...page.items]));
    }
  }

  protected isDependentSelected(dependentId: string): boolean {
    return this.selectedDependentIds.includes(dependentId);
  }

  protected toggleDependentSelected(dependentId: string): void {
    this.selectedDependentIds = this.isDependentSelected(dependentId)
      ? this.selectedDependentIds.filter((id) => id !== dependentId)
      : [...this.selectedDependentIds, dependentId];
  }

  protected enroll(): void {
    if (this.enrollForm.invalid || !this.selectedEmployeeIdInput) {
      return;
    }

    const value = this.enrollForm.getRawValue();

    if (!value.insurancePlanId) {
      return;
    }

    this.enrolling.set(true);

    this.insuranceService
      .createEnrollment(
        {
          employeeId: this.selectedEmployeeIdInput,
          insurancePlanId: value.insurancePlanId,
          startDate: value.startDate,
          employeeContribution: value.employeeContribution,
          employerContribution: value.employerContribution,
          dependentIds: this.selectedDependentIds.length > 0 ? this.selectedDependentIds : null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Employee enrolled.');
          this.enrollForm.reset({ employeeContribution: 0, employerContribution: 0 });
          this.selectedDependentIds = [];
          this.enrolling.set(false);
          this.loadEnrollments();
        },
        error: () => {
          this.toastService.error('Failed to enroll employee.');
          this.enrolling.set(false);
        },
      });
  }

  protected startAction(enrollment: InsuranceEnrollment, type: EnrollmentActionType): void {
    this.actingEnrollment.set(enrollment);
    this.actingType.set(type);
    this.approverIdInput = null;
    this.cardNumberInput = '';
    this.rejectReasonInput = '';
    this.terminateEndDateInput = '';
    this.terminateReasonInput = '';
  }

  protected cancelAction(): void {
    this.actingEnrollment.set(null);
    this.actingType.set(null);
  }

  protected confirmApprove(): void {
    const enrollment = this.actingEnrollment();

    if (!enrollment || !this.approverIdInput) {
      return;
    }

    this.actionLoading.set(true);

    this.insuranceService.approveEnrollment(enrollment.id, this.approverIdInput, this.cardNumberInput || null).subscribe({
      next: () => {
        this.toastService.success('Insurance enrollment approved.');
        this.actionLoading.set(false);
        this.cancelAction();
        this.loadEnrollments();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected confirmReject(): void {
    const enrollment = this.actingEnrollment();

    if (!enrollment || !this.rejectReasonInput) {
      return;
    }

    this.actionLoading.set(true);

    this.insuranceService.rejectEnrollment(enrollment.id, this.rejectReasonInput).subscribe({
      next: () => {
        this.toastService.success('Insurance enrollment rejected.');
        this.actionLoading.set(false);
        this.cancelAction();
        this.loadEnrollments();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }

  protected confirmTerminate(): void {
    const enrollment = this.actingEnrollment();

    if (!enrollment || !this.terminateEndDateInput) {
      return;
    }

    this.actionLoading.set(true);

    this.insuranceService.terminateEnrollment(enrollment.id, this.terminateEndDateInput, this.terminateReasonInput || null).subscribe({
      next: () => {
        this.toastService.success('Insurance enrollment terminated.');
        this.actionLoading.set(false);
        this.cancelAction();
        this.loadEnrollments();
      },
      error: () => {
        this.toastService.error('That action is not valid right now.');
        this.actionLoading.set(false);
      },
    });
  }
}
