import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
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
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    HrNavComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Leave Configuration</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="types">Leave Types</p-tab>
            <p-tab value="policies">Leave Policies</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'types') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Leave Type</h2>

              <form [formGroup]="typeForm" (ngSubmit)="createType()" class="master-data-page__form">
                <gl-input label="Code" formControlName="code" [required]="true" placeholder="e.g. ANNUAL" />
                <gl-input label="Name (English)" formControlName="name" [required]="true" placeholder="Annual Leave" />
                <gl-input label="Name (Arabic)" formControlName="arabicName" dir="rtl" />
                <label class="master-data-page__toggle" for="leave-is-paid">
                  <p-checkbox inputId="leave-is-paid" [binary]="true" formControlName="isPaid" />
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
                <label class="master-data-page__toggle" for="leave-types-show-inactive">
                  <p-checkbox
                    inputId="leave-types-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveTypes()"
                    (onChange)="toggleShowInactiveTypes()"
                  />
                  Show inactive
                </label>
              </div>

              <p-table [value]="leaveTypes()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Paid</th>
                    <th>Status</th>
                    <th class="master-data-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-t>
                  <tr>
                    <td class="master-data-page__code">{{ t.code }}</td>
                    <td>{{ t.name }}</td>
                    <td>{{ t.isPaid ? 'Paid' : 'Unpaid' }}</td>
                    <td><p-tag [severity]="t.isActive ? 'success' : 'secondary'" [value]="t.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleTypeActive(t)">{{ t.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="5" class="master-data-page__empty">No leave types yet.</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }

        @if (activeTab() === 'policies') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Leave Policy</h2>

              <form [formGroup]="policyForm" (ngSubmit)="createPolicy()" class="master-data-page__form">
                <label class="master-data-page__field" for="policy-leave-type">
                  Leave Type <span aria-hidden="true">*</span>
                  <p-select
                    inputId="policy-leave-type"
                    formControlName="leaveTypeId"
                    [options]="leaveTypes()"
                    optionLabel="name"
                    optionValue="id"
                    placeholder="Select leave type..."
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="policy-facility">
                  Facility (blank = all facilities)
                  <p-select
                    inputId="policy-facility"
                    formControlName="facilityId"
                    [options]="facilities()"
                    optionLabel="name"
                    optionValue="id"
                    placeholder="All facilities"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <div class="eval-page__row">
                  <label class="master-data-page__field" for="policy-employee-type">
                    Employee Type (blank = all)
                    <p-select
                      inputId="policy-employee-type"
                      formControlName="employeeType"
                      [options]="employeeTypes"
                      optionLabel="label"
                      optionValue="value"
                      placeholder="All employee types"
                      [showClear]="true"
                      fluid
                    />
                  </label>
                  <label class="master-data-page__field" for="policy-gender">
                    Gender (blank = all)
                    <p-select
                      inputId="policy-gender"
                      formControlName="gender"
                      [options]="genders"
                      optionLabel="label"
                      optionValue="value"
                      placeholder="All genders"
                      [showClear]="true"
                      fluid
                    />
                  </label>
                </div>
                <gl-input label="Min Job Grade Level" type="number" formControlName="minJobGradeLevel" placeholder="optional" />

                <div class="eval-page__row">
                  <gl-input label="Annual Entitlement Days" type="number" formControlName="annualEntitlementDays" [required]="true" />
                  <label class="master-data-page__field" for="policy-accrual-frequency">
                    Accrual Frequency
                    <p-select
                      inputId="policy-accrual-frequency"
                      formControlName="accrualFrequency"
                      [options]="accrualFrequencies"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                </div>
                <gl-input label="Accrual Amount / Period (Monthly only)" type="number" formControlName="accrualAmountPerPeriod" />

                <label class="master-data-page__toggle" for="leave-requires-probation-complete">
                  <p-checkbox inputId="leave-requires-probation-complete" [binary]="true" formControlName="requiresProbationComplete" />
                  Requires probation complete
                </label>
                <gl-input label="Min Service Months" type="number" formControlName="minServiceMonths" placeholder="optional" />

                <div class="eval-page__row">
                  <gl-input label="Min Request Days" type="number" formControlName="minRequestDays" placeholder="optional" />
                  <gl-input label="Max Request Days" type="number" formControlName="maxRequestDays" placeholder="optional" />
                </div>

                <label class="master-data-page__toggle" for="leave-carry-forward-allowed">
                  <p-checkbox inputId="leave-carry-forward-allowed" [binary]="true" formControlName="carryForwardAllowed" />
                  Allow carry forward
                </label>
                <div class="eval-page__row">
                  <gl-input label="Carry Forward Max Days" type="number" formControlName="carryForwardMaxDays" placeholder="optional" />
                  <gl-input label="Expiry Months After Year End" type="number" formControlName="expiryMonthsAfterYearEnd" placeholder="optional" />
                </div>

                <gl-input label="Requires Attachment Above Days" type="number" formControlName="requiresAttachmentAboveDays" placeholder="optional" />
                <label class="master-data-page__toggle" for="leave-requires-hr-approval">
                  <p-checkbox inputId="leave-requires-hr-approval" [binary]="true" formControlName="requiresHrApproval" />
                  Requires HR approval (2-stage chain)
                </label>

                <label class="master-data-page__toggle" for="leave-allow-encashment">
                  <p-checkbox inputId="leave-allow-encashment" [binary]="true" formControlName="allowEncashment" />
                  Allow encashment
                </label>
                <gl-input label="Max Encashment Days / Year" type="number" formControlName="maxEncashmentDaysPerYear" placeholder="optional" />

                <label class="master-data-page__toggle" for="leave-allow-negative-balance">
                  <p-checkbox inputId="leave-allow-negative-balance" [binary]="true" formControlName="allowNegativeBalance" />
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
                <label class="master-data-page__toggle" for="leave-policies-show-inactive">
                  <p-checkbox
                    inputId="leave-policies-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactivePolicies()"
                    (onChange)="toggleShowInactivePolicies()"
                  />
                  Show inactive
                </label>
              </div>

              <p-table [value]="leavePolicies()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Leave Type</th>
                    <th>Scope</th>
                    <th>Entitlement</th>
                    <th>Accrual</th>
                    <th>Approval</th>
                    <th>Status</th>
                    <th class="master-data-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-p>
                  <tr>
                    <td>{{ p.leaveTypeName }}</td>
                    <td>{{ p.facilityName ?? 'All facilities' }}@if (p.employeeType) { / {{ p.employeeType }} }@if (p.gender) { / {{ p.gender }} }</td>
                    <td>{{ p.annualEntitlementDays }} days</td>
                    <td>{{ p.accrualFrequency }}@if (p.accrualFrequency === 'Monthly') { ({{ p.accrualAmountPerPeriod }}/mo) }</td>
                    <td>{{ p.requiresHrApproval ? 'Manager + HR' : 'Manager only' }}</td>
                    <td><p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="p.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="togglePolicyActive(p)">{{ p.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="7" class="master-data-page__empty">No leave policies yet.</td></tr>
                </ng-template>
              </p-table>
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
  protected readonly employeeTypes = [...EMPLOYEE_TYPES];
  protected readonly genders = [...GENDERS];
  protected readonly accrualFrequencies = [...ACCRUAL_FREQUENCIES];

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

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as LeaveConfigTab);
    }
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
