import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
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
    DynamicFormComponent,
    FormsModule,
    CheckboxModule,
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

              <form (ngSubmit)="createType()" class="master-data-page__form">
                <pf-dynamic-form [definition]="typeFormDefinition()" [form]="typeForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingType()" [disabled]="!typeFormState.valid()" (pressed)="createType()">
                    {{ 'leaveConfig.types.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="leaveTypes()"
                [columns]="typeColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'leaveConfig.types.listTitle' | translate"
                [showFiltersButton]="true"
                [activeFilterSummary]="typeFilterSummary()"
                (clearFilters)="showInactiveTypes.set(false); loadTypes()"
                [rowActions]="typeRowActions()"
              >
                <ng-template glFilters>
                  <label class="master-data-page__toggle" for="leave-types-show-inactive">
                    <p-checkbox
                      inputId="leave-types-show-inactive"
                      [binary]="true"
                      [ngModel]="showInactiveTypes()"
                      (onChange)="toggleShowInactiveTypes()"
                    />
                    {{ 'common.showInactive' | translate }}
                  </label>
                </ng-template>
                <ng-template glCell="lateArrivalDeduction" let-t>
                  @if (t.isUsedForLateArrivalDeduction) {
                    <p-tag severity="info" [value]="'common.yes' | translate" />
                  } @else {
                    {{ 'common.no' | translate }}
                  }
                </ng-template>
                <ng-template glCell="status" let-t>
                  <p-tag [severity]="t.isActive ? 'success' : 'secondary'" [value]="(t.isActive ? 'common.active' : 'common.inactive') | translate" />
                </ng-template>
              </gl-data-table>
            </section>
          </div>
        }

        @if (activeTab() === 'policies') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'leaveConfig.policies.newTitle' | translate }}</h2>

              <form (ngSubmit)="createPolicy()" class="master-data-page__form">
                <pf-dynamic-form [definition]="policyFormDefinition()" [form]="policyForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingPolicy()" [disabled]="!policyFormState.valid()" (pressed)="createPolicy()">
                    {{ 'leaveConfig.policies.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="leavePolicies()"
                [columns]="policyColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'leaveConfig.policies.listTitle' | translate"
                [showFiltersButton]="true"
                [activeFilterSummary]="policyFilterSummary()"
                (clearFilters)="showInactivePolicies.set(false); loadPolicies()"
                [rowActions]="policyRowActions()"
              >
                <ng-template glFilters>
                  <label class="master-data-page__toggle" for="leave-policies-show-inactive">
                    <p-checkbox
                      inputId="leave-policies-show-inactive"
                      [binary]="true"
                      [ngModel]="showInactivePolicies()"
                      (onChange)="toggleShowInactivePolicies()"
                    />
                    {{ 'common.showInactive' | translate }}
                  </label>
                </ng-template>
                <ng-template glCell="status" let-p>
                  <p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="(p.isActive ? 'common.active' : 'common.inactive') | translate" />
                </ng-template>
              </gl-data-table>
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
  protected readonly leaveTypeFieldOptions = computed<readonly FieldOption[]>(() => this.leaveTypes().map((t) => ({ id: t.id, label: t.name })));
  protected readonly leavePolicies = signal<LeavePolicy[]>([]);
  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly employeeTypeFieldOptions = computed<readonly FieldOption[]>(() => this.employeeTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly genderFieldOptions = computed<readonly FieldOption[]>(() => this.genders().map((g) => ({ id: String(g.value), label: g.label })));
  protected readonly accrualFrequencyFieldOptions = computed<readonly FieldOption[]>(() => this.accrualFrequencies().map((f) => ({ id: String(f.value), label: f.label })));
  protected readonly creatingType = signal(false);
  protected readonly creatingPolicy = signal(false);
  protected readonly showInactiveTypes = signal(false);
  protected readonly showInactivePolicies = signal(false);

  private static readonly TYPE_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'arabicName', fieldType: 'text' },
    { key: 'isPaid', fieldType: 'checkbox' },
    { key: 'isUsedForLateArrivalDeduction', fieldType: 'checkbox' },
  ];

  protected readonly typeForm = buildFormGroup({ id: 'leave-type', fields: LeaveConfigPage.TYPE_FORM_FIELDS }, { isPaid: true, isUsedForLateArrivalDeduction: false });
  protected readonly typeFormState = trackFormInstanceState(this.typeForm);

  protected readonly typeFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'leave-type',
      fields: [
        { ...LeaveConfigPage.TYPE_FORM_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'e.g. ANNUAL' } },
        { ...LeaveConfigPage.TYPE_FORM_FIELDS[1], label: this.translate.instant('common.nameEnglish'), props: { placeholder: 'Annual Leave' } },
        { ...LeaveConfigPage.TYPE_FORM_FIELDS[2], label: this.translate.instant('common.nameArabic') },
        { ...LeaveConfigPage.TYPE_FORM_FIELDS[3], label: this.translate.instant('leaveConfig.types.paidLeave') },
        { ...LeaveConfigPage.TYPE_FORM_FIELDS[4], label: this.translate.instant('leaveConfig.types.lateArrivalDeduction') },
      ],
    };
  });

  private static readonly POLICY_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'leaveTypeId', fieldType: 'select', required: true },
    { key: 'effectiveFrom', fieldType: 'date', required: true },
    { key: 'facilityId', fieldType: 'select' },
    { key: 'employeeType', fieldType: 'select' },
    { key: 'gender', fieldType: 'select' },
    { key: 'minJobGradeLevel', fieldType: 'number' },
    { key: 'annualEntitlementDays', fieldType: 'number', required: true },
    { key: 'accrualFrequency', fieldType: 'select' },
    { key: 'accrualAmountPerPeriod', fieldType: 'number' },
    { key: 'requiresProbationComplete', fieldType: 'checkbox' },
    { key: 'minServiceMonths', fieldType: 'number' },
    { key: 'minRequestDays', fieldType: 'number' },
    { key: 'maxRequestDays', fieldType: 'number' },
    { key: 'carryForwardAllowed', fieldType: 'checkbox' },
    { key: 'carryForwardMaxDays', fieldType: 'number' },
    { key: 'expiryMonthsAfterYearEnd', fieldType: 'number' },
    { key: 'requiresAttachmentAboveDays', fieldType: 'number' },
    { key: 'requiresHrApproval', fieldType: 'checkbox' },
    { key: 'allowEncashment', fieldType: 'checkbox' },
    { key: 'maxEncashmentDaysPerYear', fieldType: 'number' },
    { key: 'allowNegativeBalance', fieldType: 'checkbox' },
    { key: 'maxNegativeBalanceDays', fieldType: 'number' },
  ];

  protected readonly policyForm = buildFormGroup(
    { id: 'leave-policy', fields: LeaveConfigPage.POLICY_FORM_FIELDS },
    { annualEntitlementDays: 21, accrualFrequency: '1', accrualAmountPerPeriod: 0 },
  );
  protected readonly policyFormState = trackFormInstanceState(this.policyForm);

  protected readonly policyFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const optionalPlaceholder = this.translate.instant('leaveConfig.policies.optionalPlaceholder');
    return {
      id: 'leave-policy',
      fields: [
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[0], label: this.translate.instant('leaveConfig.policies.leaveTypeLabel'), props: { options: this.leaveTypeFieldOptions(), placeholder: this.translate.instant('leaveConfig.policies.selectLeaveType') } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[1], label: this.translate.instant('leaveConfig.policies.effectiveFrom') },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[2], label: this.translate.instant('leaveConfig.policies.facilityLabel'), props: { options: this.facilityFieldOptions(), showClear: true, placeholder: this.translate.instant('leaveConfig.policies.allFacilities') } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[3], label: this.translate.instant('leaveConfig.policies.employeeTypeLabel'), props: { options: this.employeeTypeFieldOptions(), showClear: true, placeholder: this.translate.instant('leaveConfig.policies.allEmployeeTypes') } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[4], label: this.translate.instant('leaveConfig.policies.genderLabel'), props: { options: this.genderFieldOptions(), showClear: true, placeholder: this.translate.instant('leaveConfig.policies.allGenders') } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[5], label: this.translate.instant('leaveConfig.policies.minJobGradeLevel'), props: { placeholder: optionalPlaceholder } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[6], label: this.translate.instant('leaveConfig.policies.annualEntitlementDays') },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[7], label: this.translate.instant('leaveConfig.policies.accrualFrequencyLabel'), props: { options: this.accrualFrequencyFieldOptions() } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[8], label: this.translate.instant('leaveConfig.policies.accrualAmountPerPeriod') },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[9], label: this.translate.instant('leaveConfig.policies.requiresProbationComplete') },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[10], label: this.translate.instant('leaveConfig.policies.minServiceMonths'), props: { placeholder: optionalPlaceholder } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[11], label: this.translate.instant('leaveConfig.policies.minRequestDays'), props: { placeholder: optionalPlaceholder } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[12], label: this.translate.instant('leaveConfig.policies.maxRequestDays'), props: { placeholder: optionalPlaceholder } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[13], label: this.translate.instant('leaveConfig.policies.carryForwardAllowed') },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[14], label: this.translate.instant('leaveConfig.policies.carryForwardMaxDays'), props: { placeholder: optionalPlaceholder } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[15], label: this.translate.instant('leaveConfig.policies.expiryMonthsAfterYearEnd'), props: { placeholder: optionalPlaceholder } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[16], label: this.translate.instant('leaveConfig.policies.requiresAttachmentAboveDays'), props: { placeholder: optionalPlaceholder } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[17], label: this.translate.instant('leaveConfig.policies.requiresHrApproval') },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[18], label: this.translate.instant('leaveConfig.policies.allowEncashment') },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[19], label: this.translate.instant('leaveConfig.policies.maxEncashmentDaysPerYear'), props: { placeholder: optionalPlaceholder } },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[20], label: this.translate.instant('leaveConfig.policies.allowNegativeBalance') },
        { ...LeaveConfigPage.POLICY_FORM_FIELDS[21], label: this.translate.instant('leaveConfig.policies.maxNegativeBalanceDays'), props: { placeholder: optionalPlaceholder } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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

  protected readonly typeFilterSummary = computed(() => (this.showInactiveTypes() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly typeColumns = computed<DataTableColumn<LeaveType>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      {
        key: 'paid',
        header: this.translate.instant('leaveConfig.types.columnPaid'),
        cell: (row) => this.translate.instant(row.isPaid ? 'leaveConfig.types.paid' : 'leaveConfig.types.unpaid'),
      },
      { key: 'lateArrivalDeduction', header: this.translate.instant('leaveConfig.types.columnLateArrivalDeduction'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly typeRowActions = computed<DataTableRowAction<LeaveType>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-bolt',
        label: this.translate.instant('leaveConfig.types.setLateArrivalDeduction'),
        visible: (row) => !row.isUsedForLateArrivalDeduction,
        onClick: (row) => this.toggleTypeLateArrivalDeduction(row),
      },
      {
        icon: 'pi pi-bolt-slash',
        label: this.translate.instant('leaveConfig.types.unsetLateArrivalDeduction'),
        visible: (row) => row.isUsedForLateArrivalDeduction,
        onClick: (row) => this.toggleTypeLateArrivalDeduction(row),
      },
      {
        icon: 'pi pi-check',
        label: this.translate.instant('common.activate'),
        severity: 'success',
        visible: (row) => !row.isActive,
        onClick: (row) => this.toggleTypeActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger',
        visible: (row) => row.isActive,
        onClick: (row) => this.toggleTypeActive(row),
      },
    ];
  });

  protected readonly policyFilterSummary = computed(() => (this.showInactivePolicies() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly policyColumns = computed<DataTableColumn<LeavePolicy>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'leaveType', header: this.translate.instant('leaveConfig.policies.leaveTypeLabel'), alwaysVisible: true, cell: (row) => row.leaveTypeName },
      { key: 'effectiveFrom', header: this.translate.instant('leaveConfig.policies.effectiveFrom'), cell: (row) => row.effectiveFrom },
      {
        key: 'scope',
        header: this.translate.instant('leaveConfig.policies.columnScope'),
        cell: (row) => {
          const parts = [row.facilityName ?? this.translate.instant('leaveConfig.policies.allFacilities')];
          if (row.employeeType) parts.push(this.employeeTypeLabel(row.employeeType));
          if (row.gender) parts.push(this.genderLabel(row.gender));
          return parts.join(' / ');
        },
      },
      {
        key: 'entitlement',
        header: this.translate.instant('leaveConfig.policies.columnEntitlement'),
        cell: (row) => `${row.annualEntitlementDays} ${this.translate.instant('leaveConfig.policies.days')}`,
      },
      {
        key: 'accrual',
        header: this.translate.instant('leaveConfig.policies.columnAccrual'),
        cell: (row) => {
          const label = this.accrualFrequencyLabel(row.accrualFrequency);
          return row.accrualFrequency === 'Monthly'
            ? `${label} (${row.accrualAmountPerPeriod}${this.translate.instant('leaveConfig.policies.perMonthSuffix')})`
            : label;
        },
      },
      {
        key: 'approval',
        header: this.translate.instant('leaveConfig.policies.columnApproval'),
        cell: (row) => this.translate.instant(row.requiresHrApproval ? 'leaveConfig.policies.approvalManagerHr' : 'leaveConfig.policies.approvalManagerOnly'),
      },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly policyRowActions = computed<DataTableRowAction<LeavePolicy>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-check',
        label: this.translate.instant('common.activate'),
        severity: 'success',
        visible: (row) => !row.isActive,
        onClick: (row) => this.togglePolicyActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger',
        visible: (row) => row.isActive,
        onClick: (row) => this.togglePolicyActive(row),
      },
    ];
  });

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

    this.leavePolicyService
      .create(
        {
          leaveTypeId: value.leaveTypeId,
          effectiveFrom: value.effectiveFrom,
          facilityId: value.facilityId,
          employeeType: value.employeeType === null ? null : Number(value.employeeType),
          gender: value.gender === null ? null : Number(value.gender),
          minJobGradeLevel: value.minJobGradeLevel,
          annualEntitlementDays: value.annualEntitlementDays,
          accrualFrequency: Number(value.accrualFrequency),
          accrualAmountPerPeriod: value.accrualAmountPerPeriod,
          requiresProbationComplete: value.requiresProbationComplete,
          minServiceMonths: value.minServiceMonths,
          minRequestDays: value.minRequestDays,
          maxRequestDays: value.maxRequestDays,
          carryForwardAllowed: value.carryForwardAllowed,
          carryForwardMaxDays: value.carryForwardMaxDays,
          expiryMonthsAfterYearEnd: value.expiryMonthsAfterYearEnd,
          requiresAttachmentAboveDays: value.requiresAttachmentAboveDays,
          requiresHrApproval: value.requiresHrApproval,
          allowEncashment: value.allowEncashment,
          maxEncashmentDaysPerYear: value.maxEncashmentDaysPerYear,
          allowNegativeBalance: value.allowNegativeBalance,
          maxNegativeBalanceDays: value.maxNegativeBalanceDays,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('leaveConfig.policies.toast.created'));
          this.policyForm.reset({ annualEntitlementDays: 21, accrualFrequency: '1', accrualAmountPerPeriod: 0, effectiveFrom: '' });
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

  protected loadTypes(): void {
    this.leaveTypeService.list(this.showInactiveTypes()).subscribe((types) => this.leaveTypes.set([...types]));
  }

  protected loadPolicies(): void {
    this.leavePolicyService.list(null, this.showInactivePolicies()).subscribe((policies) => this.leavePolicies.set([...policies]));
  }
}
