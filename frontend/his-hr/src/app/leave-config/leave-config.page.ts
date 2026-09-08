import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'leaveConfig.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="types">{{ 'leaveConfig.tabs.types' | translate }}</p-tab>
            <p-tab value="policies">{{ 'leaveConfig.tabs.policies' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'types') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'leaveConfig.types.newTitle' | translate }}</h2>

              <form [formGroup]="typeForm" (ngSubmit)="createType()" class="master-data-page__form">
                <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. ANNUAL" />
                <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" placeholder="Annual Leave" />
                <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" />
                <label class="master-data-page__toggle" for="leave-is-paid">
                  <p-checkbox inputId="leave-is-paid" [binary]="true" formControlName="isPaid" />
                  {{ 'leaveConfig.types.paidLeave' | translate }}
                </label>
                <label class="master-data-page__toggle" for="leave-is-late-arrival-deduction">
                  <p-checkbox inputId="leave-is-late-arrival-deduction" [binary]="true" formControlName="isUsedForLateArrivalDeduction" />
                  {{ 'leaveConfig.types.lateArrivalDeduction' | translate }}
                </label>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingType()" [disabled]="typeForm.invalid" (pressed)="createType()">
                    {{ 'leaveConfig.types.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'leaveConfig.types.listTitle' | translate }}</h2>
                <label class="master-data-page__toggle" for="leave-types-show-inactive">
                  <p-checkbox
                    inputId="leave-types-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveTypes()"
                    (onChange)="toggleShowInactiveTypes()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>

              <p-table [value]="leaveTypes()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'leaveConfig.types.columnPaid' | translate }}</th>
                    <th>{{ 'leaveConfig.types.columnLateArrivalDeduction' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-t>
                  <tr>
                    <td class="master-data-page__code">{{ t.code }}</td>
                    <td>{{ t.name }}</td>
                    <td>{{ (t.isPaid ? 'leaveConfig.types.paid' : 'leaveConfig.types.unpaid') | translate }}</td>
                    <td>
                      @if (t.isUsedForLateArrivalDeduction) {
                        <p-tag severity="info" [value]="'common.yes' | translate" />
                      } @else {
                        {{ 'common.no' | translate }}
                      }
                    </td>
                    <td><p-tag [severity]="t.isActive ? 'success' : 'secondary'" [value]="(t.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleTypeLateArrivalDeduction(t)">
                        {{ (t.isUsedForLateArrivalDeduction ? 'leaveConfig.types.unsetLateArrivalDeduction' : 'leaveConfig.types.setLateArrivalDeduction') | translate }}
                      </gl-button>
                      <gl-button variant="ghost" (pressed)="toggleTypeActive(t)">
                        {{ (t.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                      </gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="6" class="master-data-page__empty">{{ 'leaveConfig.types.empty' | translate }}</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }

        @if (activeTab() === 'policies') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'leaveConfig.policies.newTitle' | translate }}</h2>

              <form [formGroup]="policyForm" (ngSubmit)="createPolicy()" class="master-data-page__form">
                <label class="master-data-page__field" for="policy-leave-type">
                  {{ 'leaveConfig.policies.leaveTypeLabel' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="policy-leave-type"
                    formControlName="leaveTypeId"
                    [options]="leaveTypes()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'leaveConfig.policies.selectLeaveType' | translate"
                    fluid
                  />
                </label>
                <gl-input
                  [label]="'leaveConfig.policies.effectiveFrom' | translate"
                  type="date"
                  placeholder="YYYY-MM-DD"
                  formControlName="effectiveFrom"
                  [required]="true"
                />
                <label class="master-data-page__field" for="policy-facility">
                  {{ 'leaveConfig.policies.facilityLabel' | translate }}
                  <p-select
                    inputId="policy-facility"
                    formControlName="facilityId"
                    [options]="facilities()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'leaveConfig.policies.allFacilities' | translate"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <div class="eval-page__row">
                  <label class="master-data-page__field" for="policy-employee-type">
                    {{ 'leaveConfig.policies.employeeTypeLabel' | translate }}
                    <p-select
                      inputId="policy-employee-type"
                      formControlName="employeeType"
                      [options]="employeeTypes()"
                      optionLabel="label"
                      optionValue="value"
                      [placeholder]="'leaveConfig.policies.allEmployeeTypes' | translate"
                      [showClear]="true"
                      fluid
                    />
                  </label>
                  <label class="master-data-page__field" for="policy-gender">
                    {{ 'leaveConfig.policies.genderLabel' | translate }}
                    <p-select
                      inputId="policy-gender"
                      formControlName="gender"
                      [options]="genders()"
                      optionLabel="label"
                      optionValue="value"
                      [placeholder]="'leaveConfig.policies.allGenders' | translate"
                      [showClear]="true"
                      fluid
                    />
                  </label>
                </div>
                <gl-input
                  [label]="'leaveConfig.policies.minJobGradeLevel' | translate"
                  type="number"
                  formControlName="minJobGradeLevel"
                  [placeholder]="'leaveConfig.policies.optionalPlaceholder' | translate"
                />

                <div class="eval-page__row">
                  <gl-input [label]="'leaveConfig.policies.annualEntitlementDays' | translate" type="number" formControlName="annualEntitlementDays" [required]="true" />
                  <label class="master-data-page__field" for="policy-accrual-frequency">
                    {{ 'leaveConfig.policies.accrualFrequencyLabel' | translate }}
                    <p-select
                      inputId="policy-accrual-frequency"
                      formControlName="accrualFrequency"
                      [options]="accrualFrequencies()"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                </div>
                <gl-input [label]="'leaveConfig.policies.accrualAmountPerPeriod' | translate" type="number" formControlName="accrualAmountPerPeriod" />

                <label class="master-data-page__toggle" for="leave-requires-probation-complete">
                  <p-checkbox inputId="leave-requires-probation-complete" [binary]="true" formControlName="requiresProbationComplete" />
                  {{ 'leaveConfig.policies.requiresProbationComplete' | translate }}
                </label>
                <gl-input
                  [label]="'leaveConfig.policies.minServiceMonths' | translate"
                  type="number"
                  formControlName="minServiceMonths"
                  [placeholder]="'leaveConfig.policies.optionalPlaceholder' | translate"
                />

                <div class="eval-page__row">
                  <gl-input
                    [label]="'leaveConfig.policies.minRequestDays' | translate"
                    type="number"
                    formControlName="minRequestDays"
                    [placeholder]="'leaveConfig.policies.optionalPlaceholder' | translate"
                  />
                  <gl-input
                    [label]="'leaveConfig.policies.maxRequestDays' | translate"
                    type="number"
                    formControlName="maxRequestDays"
                    [placeholder]="'leaveConfig.policies.optionalPlaceholder' | translate"
                  />
                </div>

                <label class="master-data-page__toggle" for="leave-carry-forward-allowed">
                  <p-checkbox inputId="leave-carry-forward-allowed" [binary]="true" formControlName="carryForwardAllowed" />
                  {{ 'leaveConfig.policies.carryForwardAllowed' | translate }}
                </label>
                <div class="eval-page__row">
                  <gl-input
                    [label]="'leaveConfig.policies.carryForwardMaxDays' | translate"
                    type="number"
                    formControlName="carryForwardMaxDays"
                    [placeholder]="'leaveConfig.policies.optionalPlaceholder' | translate"
                  />
                  <gl-input
                    [label]="'leaveConfig.policies.expiryMonthsAfterYearEnd' | translate"
                    type="number"
                    formControlName="expiryMonthsAfterYearEnd"
                    [placeholder]="'leaveConfig.policies.optionalPlaceholder' | translate"
                  />
                </div>

                <gl-input
                  [label]="'leaveConfig.policies.requiresAttachmentAboveDays' | translate"
                  type="number"
                  formControlName="requiresAttachmentAboveDays"
                  [placeholder]="'leaveConfig.policies.optionalPlaceholder' | translate"
                />
                <label class="master-data-page__toggle" for="leave-requires-hr-approval">
                  <p-checkbox inputId="leave-requires-hr-approval" [binary]="true" formControlName="requiresHrApproval" />
                  {{ 'leaveConfig.policies.requiresHrApproval' | translate }}
                </label>

                <label class="master-data-page__toggle" for="leave-allow-encashment">
                  <p-checkbox inputId="leave-allow-encashment" [binary]="true" formControlName="allowEncashment" />
                  {{ 'leaveConfig.policies.allowEncashment' | translate }}
                </label>
                <gl-input
                  [label]="'leaveConfig.policies.maxEncashmentDaysPerYear' | translate"
                  type="number"
                  formControlName="maxEncashmentDaysPerYear"
                  [placeholder]="'leaveConfig.policies.optionalPlaceholder' | translate"
                />

                <label class="master-data-page__toggle" for="leave-allow-negative-balance">
                  <p-checkbox inputId="leave-allow-negative-balance" [binary]="true" formControlName="allowNegativeBalance" />
                  {{ 'leaveConfig.policies.allowNegativeBalance' | translate }}
                </label>
                <gl-input
                  [label]="'leaveConfig.policies.maxNegativeBalanceDays' | translate"
                  type="number"
                  formControlName="maxNegativeBalanceDays"
                  [placeholder]="'leaveConfig.policies.optionalPlaceholder' | translate"
                />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingPolicy()" [disabled]="policyForm.invalid" (pressed)="createPolicy()">
                    {{ 'leaveConfig.policies.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'leaveConfig.policies.listTitle' | translate }}</h2>
                <label class="master-data-page__toggle" for="leave-policies-show-inactive">
                  <p-checkbox
                    inputId="leave-policies-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactivePolicies()"
                    (onChange)="toggleShowInactivePolicies()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>

              <p-table [value]="leavePolicies()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'leaveConfig.policies.leaveTypeLabel' | translate }}</th>
                    <th>{{ 'leaveConfig.policies.effectiveFrom' | translate }}</th>
                    <th>{{ 'leaveConfig.policies.columnScope' | translate }}</th>
                    <th>{{ 'leaveConfig.policies.columnEntitlement' | translate }}</th>
                    <th>{{ 'leaveConfig.policies.columnAccrual' | translate }}</th>
                    <th>{{ 'leaveConfig.policies.columnApproval' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-p>
                  <tr>
                    <td>{{ p.leaveTypeName }}</td>
                    <td>{{ p.effectiveFrom }}</td>
                    <td>
                      {{ p.facilityName ?? ('leaveConfig.policies.allFacilities' | translate) }}
                      @if (p.employeeType) { / {{ employeeTypeLabel(p.employeeType) }} }
                      @if (p.gender) { / {{ genderLabel(p.gender) }} }
                    </td>
                    <td>{{ p.annualEntitlementDays }} {{ 'leaveConfig.policies.days' | translate }}</td>
                    <td>
                      {{ accrualFrequencyLabel(p.accrualFrequency) }}
                      @if (p.accrualFrequency === 'Monthly') { ({{ p.accrualAmountPerPeriod }}{{ 'leaveConfig.policies.perMonthSuffix' | translate }}) }
                    </td>
                    <td>{{ (p.requiresHrApproval ? 'leaveConfig.policies.approvalManagerHr' : 'leaveConfig.policies.approvalManagerOnly') | translate }}</td>
                    <td><p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="(p.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="togglePolicyActive(p)">
                        {{ (p.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                      </gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="8" class="master-data-page__empty">{{ 'leaveConfig.policies.empty' | translate }}</td></tr>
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
  private readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<LeaveConfigTab>('types');

  protected readonly employeeTypes = computed(() => {
    this.translate.currentLang();
    return EMPLOYEE_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`leaveConfig.policies.employeeTypes.${this.toCamelKey(t.name)}`) }));
  });

  protected readonly genders = computed(() => {
    this.translate.currentLang();
    return GENDERS.map((g) => ({ value: g.value, label: this.translate.instant(`leaveConfig.policies.genders.${this.toCamelKey(g.name)}`) }));
  });

  protected readonly accrualFrequencies = computed(() => {
    this.translate.currentLang();
    return ACCRUAL_FREQUENCIES.map((f) => ({ value: f.value, label: this.translate.instant(`leaveConfig.policies.accrualFrequencyTypes.${f.translationKey}`) }));
  });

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
    isUsedForLateArrivalDeduction: [false],
  });

  protected readonly policyForm = this.formBuilder.nonNullable.group({
    leaveTypeId: [null as string | null, Validators.required],
    effectiveFrom: ['', Validators.required],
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

  protected employeeTypeLabel(name: string): string {
    const match = EMPLOYEE_TYPES.find((t) => t.name === name);
    return match ? this.translate.instant(`leaveConfig.policies.employeeTypes.${this.toCamelKey(match.name)}`) : name;
  }

  protected genderLabel(name: string): string {
    const match = GENDERS.find((g) => g.name === name);
    return match ? this.translate.instant(`leaveConfig.policies.genders.${this.toCamelKey(match.name)}`) : name;
  }

  protected accrualFrequencyLabel(name: string): string {
    const match = ACCRUAL_FREQUENCIES.find((f) => f.name === name);
    return match ? this.translate.instant(`leaveConfig.policies.accrualFrequencyTypes.${match.translationKey}`) : name;
  }

  private toCamelKey(name: string): string {
    return name.charAt(0).toLowerCase() + name.slice(1);
  }

  protected createType(): void {
    if (this.typeForm.invalid) {
      return;
    }

    const value = this.typeForm.getRawValue();
    this.creatingType.set(true);

    this.leaveTypeService
      .create(
        {
          code: value.code,
          name: value.name,
          isPaid: value.isPaid,
          arabicName: value.arabicName || null,
          isUsedForLateArrivalDeduction: value.isUsedForLateArrivalDeduction,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('leaveConfig.types.toast.created'));
          this.typeForm.reset({ isPaid: true, isUsedForLateArrivalDeduction: false });
          this.creatingType.set(false);
          this.loadTypes();
        },
        error: () => {
          this.toastService.error(this.translate.instant('leaveConfig.types.toast.createFailed'));
          this.creatingType.set(false);
        },
      });
  }

  protected toggleTypeLateArrivalDeduction(type: LeaveType): void {
    this.leaveTypeService
      .update({ id: type.id, name: type.name, isPaid: type.isPaid, arabicName: type.arabicName, isUsedForLateArrivalDeduction: !type.isUsedForLateArrivalDeduction })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('leaveConfig.types.toast.updated'));
          this.loadTypes();
        },
        error: () => {
          this.toastService.error(this.translate.instant('leaveConfig.types.toast.updateFailed'));
        },
      });
  }

  protected toggleTypeActive(type: LeaveType): void {
    const nextActive = !type.isActive;

    this.leaveTypeService.setActive(type.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'leaveConfig.types.toast.activated' : 'leaveConfig.types.toast.deactivated'));
        this.loadTypes();
      },
      error: () => this.toastService.error(this.translate.instant('leaveConfig.types.toast.updateStatusFailed')),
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
        this.toastService.success(this.translate.instant('leaveConfig.policies.toast.created'));
        this.policyForm.reset({ annualEntitlementDays: 21, accrualFrequency: 1, accrualAmountPerPeriod: 0, effectiveFrom: '' });
        this.creatingPolicy.set(false);
        this.loadPolicies();
      },
      error: () => {
        this.toastService.error(this.translate.instant('leaveConfig.policies.toast.createFailed'));
        this.creatingPolicy.set(false);
      },
    });
  }

  protected togglePolicyActive(policy: LeavePolicy): void {
    const nextActive = !policy.isActive;

    this.leavePolicyService.setActive(policy.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'leaveConfig.policies.toast.activated' : 'leaveConfig.policies.toast.deactivated'));
        this.loadPolicies();
      },
      error: () => this.toastService.error(this.translate.instant('leaveConfig.policies.toast.updateStatusFailed')),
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
