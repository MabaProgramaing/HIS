import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { EMPLOYEE_TYPES, GENDERS } from '../employees/employee.models';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { ACCRUAL_FREQUENCIES, LeavePolicy, LeaveType } from './leave-config.models';
import { LeavePolicyService, LeaveTypeService } from './leave-config.service';

type LeaveConfigTab = 'types' | 'policies';

@Component({
  selector: 'his-hr-leave-config-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Leave Configuration</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'types'" (click)="activeTab.set('types')">
            Leave Types
          </button>
          <button type="button" role="tab" class="master-data-page__tab" [class.master-data-page__tab--active]="activeTab() === 'policies'" (click)="activeTab.set('policies')">
            Leave Policies
          </button>
        </div>

        @if (activeTab() === 'types') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Leave Type</h2>

              <form [formGroup]="typeForm" (ngSubmit)="createType()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. ANNUAL" />
                <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="Annual Leave" />
                <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" />
                <label class="master-data-page__toggle">
                  <input type="checkbox" formControlName="isPaid" />
                  Paid leave
                </label>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingType()" [disabled]="typeForm.invalid" (pressed)="createType()">Add Leave Type</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Leave Types</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveTypes()" (change)="toggleShowInactiveTypes()" />
                  Show inactive
                </label>
              </div>

              @if (leaveTypes().length === 0) {
                <p class="master-data-page__empty">No leave types yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Code</th>
                        <th>Name</th>
                        <th>Paid</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (t of leaveTypes(); track t.id) {
                        <tr>
                          <td class="master-data-page__code">{{ t.code }}</td>
                          <td>{{ t.name }}</td>
                          <td>{{ t.isPaid ? 'Paid' : 'Unpaid' }}</td>
                          <td>{{ t.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="toggleTypeActive(t)">{{ t.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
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

        @if (activeTab() === 'policies') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Leave Policy</h2>

              <form [formGroup]="policyForm" (ngSubmit)="createPolicy()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Leave Type <span aria-hidden="true">*</span>
                  <select class="master-data-page__select" formControlName="leaveTypeId">
                    <option [ngValue]="null">Select leave type...</option>
                    @for (t of leaveTypes(); track t.id) {
                      <option [ngValue]="t.id">{{ t.name }}</option>
                    }
                  </select>
                </label>
                <label class="master-data-page__field">
                  Facility (blank = all facilities)
                  <select class="master-data-page__select" formControlName="facilityId">
                    <option [ngValue]="null">All facilities</option>
                    @for (f of facilities(); track f.id) {
                      <option [ngValue]="f.id">{{ f.name }}</option>
                    }
                  </select>
                </label>
                <div class="eval-page__row">
                  <label class="master-data-page__field">
                    Employee Type (blank = all)
                    <select class="master-data-page__select" formControlName="employeeType">
                      <option [ngValue]="null">All employee types</option>
                      @for (et of employeeTypes; track et.value) {
                        <option [ngValue]="et.value">{{ et.label }}</option>
                      }
                    </select>
                  </label>
                  <label class="master-data-page__field">
                    Gender (blank = all)
                    <select class="master-data-page__select" formControlName="gender">
                      <option [ngValue]="null">All genders</option>
                      @for (g of genders; track g.value) {
                        <option [ngValue]="g.value">{{ g.label }}</option>
                      }
                    </select>
                  </label>
                </div>
                <gl-input label="Min Job Grade Level" type="number" formControlName="minJobGradeLevel" placeholder="optional" />

                <div class="eval-page__row">
                  <gl-input label="Annual Entitlement Days" type="number" formControlName="annualEntitlementDays" [required]="true" />
                  <label class="master-data-page__field">
                    Accrual Frequency
                    <select class="master-data-page__select" formControlName="accrualFrequency">
                      @for (freq of accrualFrequencies; track freq.value) {
                        <option [ngValue]="freq.value">{{ freq.label }}</option>
                      }
                    </select>
                  </label>
                </div>
                <gl-input label="Accrual Amount / Period (Monthly only)" type="number" formControlName="accrualAmountPerPeriod" />

                <label class="master-data-page__toggle">
                  <input type="checkbox" formControlName="requiresProbationComplete" />
                  Requires probation complete
                </label>
                <gl-input label="Min Service Months" type="number" formControlName="minServiceMonths" placeholder="optional" />

                <div class="eval-page__row">
                  <gl-input label="Min Request Days" type="number" formControlName="minRequestDays" placeholder="optional" />
                  <gl-input label="Max Request Days" type="number" formControlName="maxRequestDays" placeholder="optional" />
                </div>

                <label class="master-data-page__toggle">
                  <input type="checkbox" formControlName="carryForwardAllowed" />
                  Allow carry forward
                </label>
                <div class="eval-page__row">
                  <gl-input label="Carry Forward Max Days" type="number" formControlName="carryForwardMaxDays" placeholder="optional" />
                  <gl-input label="Expiry Months After Year End" type="number" formControlName="expiryMonthsAfterYearEnd" placeholder="optional" />
                </div>

                <gl-input label="Requires Attachment Above Days" type="number" formControlName="requiresAttachmentAboveDays" placeholder="optional" />
                <label class="master-data-page__toggle">
                  <input type="checkbox" formControlName="requiresHrApproval" />
                  Requires HR approval (2-stage chain)
                </label>

                <label class="master-data-page__toggle">
                  <input type="checkbox" formControlName="allowEncashment" />
                  Allow encashment
                </label>
                <gl-input label="Max Encashment Days / Year" type="number" formControlName="maxEncashmentDaysPerYear" placeholder="optional" />

                <label class="master-data-page__toggle">
                  <input type="checkbox" formControlName="allowNegativeBalance" />
                  Allow negative balance
                </label>
                <gl-input label="Max Negative Balance Days" type="number" formControlName="maxNegativeBalanceDays" placeholder="optional" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingPolicy()" [disabled]="policyForm.invalid" (pressed)="createPolicy()">Add Leave Policy</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Leave Policies</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactivePolicies()" (change)="toggleShowInactivePolicies()" />
                  Show inactive
                </label>
              </div>

              @if (leavePolicies().length === 0) {
                <p class="master-data-page__empty">No leave policies yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Leave Type</th>
                        <th>Scope</th>
                        <th>Entitlement</th>
                        <th>Accrual</th>
                        <th>Approval</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (p of leavePolicies(); track p.id) {
                        <tr>
                          <td>{{ p.leaveTypeName }}</td>
                          <td>{{ p.facilityName ?? 'All facilities' }}@if (p.employeeType) { / {{ p.employeeType }} }@if (p.gender) { / {{ p.gender }} }</td>
                          <td>{{ p.annualEntitlementDays }} days</td>
                          <td>{{ p.accrualFrequency }}@if (p.accrualFrequency === 'Monthly') { ({{ p.accrualAmountPerPeriod }}/mo) }</td>
                          <td>{{ p.requiresHrApproval ? 'Manager + HR' : 'Manager only' }}</td>
                          <td>{{ p.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="togglePolicyActive(p)">{{ p.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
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
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class LeaveConfigPage {
  private readonly leaveTypeService = inject(LeaveTypeService);
  private readonly leavePolicyService = inject(LeavePolicyService);
  private readonly facilityService = inject(FacilityService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly activeTab = signal<LeaveConfigTab>('types');
  protected readonly employeeTypes = EMPLOYEE_TYPES;
  protected readonly genders = GENDERS;
  protected readonly accrualFrequencies = ACCRUAL_FREQUENCIES;

  protected readonly leaveTypes = signal<LeaveType[]>([]);
  protected readonly leavePolicies = signal<LeavePolicy[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly creatingType = signal(false);
  protected readonly creatingPolicy = signal(false);
  protected readonly showInactiveTypes = signal(false);
  protected readonly showInactivePolicies = signal(false);

  protected readonly typeForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    isPaid: [true],
  });

  protected readonly policyForm = this.formBuilder.nonNullable.group({
    leaveTypeId: [null as string | null, Validators.required],
    facilityId: [null as string | null],
    employeeType: [null as number | null],
    gender: [null as number | null],
    minJobGradeLevel: [null as number | null],
    annualEntitlementDays: [21, Validators.required],
    accrualFrequency: [1],
    accrualAmountPerPeriod: [0],
    requiresProbationComplete: [false],
    minServiceMonths: [null as number | null],
    minRequestDays: [null as number | null],
    maxRequestDays: [null as number | null],
    carryForwardAllowed: [false],
    carryForwardMaxDays: [null as number | null],
    expiryMonthsAfterYearEnd: [null as number | null],
    requiresAttachmentAboveDays: [null as number | null],
    requiresHrApproval: [false],
    allowEncashment: [false],
    maxEncashmentDaysPerYear: [null as number | null],
    allowNegativeBalance: [false],
    maxNegativeBalanceDays: [null as number | null],
  });

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.loadTypes();
    this.loadPolicies();
  }

  protected createType(): void {
    if (this.typeForm.invalid) {
      return;
    }

    const value = this.typeForm.getRawValue();
    this.creatingType.set(true);

    this.leaveTypeService.create({ code: value.code, name: value.name, isPaid: value.isPaid, arabicName: value.arabicName || null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Leave type created.');
        this.typeForm.reset({ isPaid: true });
        this.creatingType.set(false);
        this.loadTypes();
      },
      error: () => {
        this.toastService.error('Failed to create leave type.');
        this.creatingType.set(false);
      },
    });
  }

  protected toggleTypeActive(type: LeaveType): void {
    const nextActive = !type.isActive;

    this.leaveTypeService.setActive(type.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Leave type activated.' : 'Leave type deactivated.');
        this.loadTypes();
      },
      error: () => this.toastService.error('Failed to update leave type status.'),
    });
  }

  protected toggleShowInactiveTypes(): void {
    this.showInactiveTypes.update((v) => !v);
    this.loadTypes();
  }

  protected createPolicy(): void {
    if (this.policyForm.invalid) {
      return;
    }

    const value = this.policyForm.getRawValue();

    if (!value.leaveTypeId) {
      return;
    }

    this.creatingPolicy.set(true);

    this.leavePolicyService.create({ ...value, leaveTypeId: value.leaveTypeId } as never, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Leave policy created.');
        this.policyForm.reset({ annualEntitlementDays: 21, accrualFrequency: 1, accrualAmountPerPeriod: 0 });
        this.creatingPolicy.set(false);
        this.loadPolicies();
      },
      error: () => {
        this.toastService.error('Failed to create leave policy.');
        this.creatingPolicy.set(false);
      },
    });
  }

  protected togglePolicyActive(policy: LeavePolicy): void {
    const nextActive = !policy.isActive;

    this.leavePolicyService.setActive(policy.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Leave policy activated.' : 'Leave policy deactivated.');
        this.loadPolicies();
      },
      error: () => this.toastService.error('Failed to update leave policy status.'),
    });
  }

  protected toggleShowInactivePolicies(): void {
    this.showInactivePolicies.update((v) => !v);
    this.loadPolicies();
  }

  private loadTypes(): void {
    this.leaveTypeService.list(this.showInactiveTypes()).subscribe((types) => this.leaveTypes.set([...types]));
  }

  private loadPolicies(): void {
    this.leavePolicyService.list(null, this.showInactivePolicies()).subscribe((policies) => this.leavePolicies.set([...policies]));
  }
}
