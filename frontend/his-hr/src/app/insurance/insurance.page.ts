import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, InputComponent,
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
import { EssService } from '../ess/ess.service';
import { EmployeeDependent } from '../employee-dependents/employee-dependents.models';
import { EmployeeDependentService } from '../employee-dependents/employee-dependents.service';
import { INSURANCE_COVERAGE_TYPES, INSURANCE_ENROLLMENT_STATUSES, InsuranceEnrollment, InsurancePlan, InsuranceProvider } from './insurance.models';
import { InsuranceService } from './insurance.service';

type InsuranceTab = 'providers' | 'plans' | 'enrollments';
type EnrollmentActionType = 'approve' | 'reject' | 'terminate';

@Component({
  selector: 'his-hr-insurance-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    DynamicFormComponent,
    FormsModule,
    CheckboxModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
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
        <h1>{{ 'insurance.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="providers">{{ 'insurance.tabs.providers' | translate }}</p-tab>
            <p-tab value="plans">{{ 'insurance.tabs.plans' | translate }}</p-tab>
            <p-tab value="enrollments">{{ 'insurance.tabs.enrollments' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'providers') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'insurance.providers.newTitle' | translate }}</h2>
              <form (ngSubmit)="createProvider()" class="master-data-page__form">
                <pf-dynamic-form [definition]="providerFormDefinition()" [form]="providerForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingProvider()" [disabled]="!providerFormState.valid()" (pressed)="createProvider()">
                    {{ 'insurance.providers.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="providers()"
                [columns]="providerColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'insurance.providers.listTitle' | translate"
                [rowActions]="providerRowActions()"
              >
                <ng-template glCell="status" let-p>
                  <p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="(p.isActive ? 'common.active' : 'common.inactive') | translate" />
                </ng-template>
              </gl-data-table>
            </section>
          </div>
        }

        @if (activeTab() === 'plans') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'insurance.plans.newTitle' | translate }}</h2>
              <form (ngSubmit)="createPlan()" class="master-data-page__form">
                <pf-dynamic-form [definition]="planFormDefinition()" [form]="planForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingPlan()" [disabled]="!planFormState.valid()" (pressed)="createPlan()">{{ 'insurance.plans.addButton' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="plans()"
                [columns]="planColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'insurance.plans.listTitle' | translate"
                [rowActions]="planRowActions()"
              >
                <ng-template glCell="status" let-p>
                  <p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="(p.isActive ? 'common.active' : 'common.inactive') | translate" />
                </ng-template>
              </gl-data-table>
            </section>
          </div>
        }

        @if (activeTab() === 'enrollments') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'insurance.enrollments.employeeCardTitle' | translate }}</h2>
            <label class="master-data-page__field" for="insurance-employee">
              {{ 'insurance.enrollments.employee' | translate }}
              <p-select
                inputId="insurance-employee"
                [(ngModel)]="selectedEmployeeIdInput"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="onEmployeeChange()"
                [options]="employeeOptions()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'insurance.enrollments.selectEmployee' | translate"
                [showClear]="true"
                [filter]="true"
                fluid
              />
            </label>
          </section>

          @if (selectedEmployeeIdInput) {
            <div class="master-data-page__grid">
              <section class="master-data-page__card">
                <h2 class="master-data-page__card-title">{{ 'insurance.enrollments.newTitle' | translate }}</h2>
                <form (ngSubmit)="enroll()" class="master-data-page__form">
                  <pf-dynamic-form [definition]="enrollFormDefinition()" [form]="enrollForm" />

                  @if (dependents().length > 0) {
                    <div class="master-data-page__field">
                      {{ 'insurance.enrollments.dependentsToCover' | translate }}
                      @for (d of dependents(); track d.id) {
                        <label class="master-data-page__toggle" for="insurance-dependent-{{ d.id }}">
                          <p-checkbox
                            inputId="insurance-dependent-{{ d.id }}"
                            [binary]="true"
                            [ngModel]="isDependentSelected(d.id)"
                            [ngModelOptions]="{ standalone: true }"
                            (onChange)="toggleDependentSelected(d.id)"
                          />
                          {{ d.fullName }} ({{ d.relationship }})
                        </label>
                      }
                    </div>
                  }

                  <div class="master-data-page__form-actions">
                    <gl-button [loading]="enrolling()" [disabled]="!enrollFormState.valid()" (pressed)="enroll()">{{ 'insurance.enrollments.enrollButton' | translate }}</gl-button>
                  </div>
                </form>
              </section>

              <section class="master-data-page__card">
                <gl-data-table
                  [items]="enrollments()"
                  [columns]="enrollmentColumns()"
                  [lazy]="false"
                  [rowKey]="'id'"
                  [title]="'insurance.enrollments.listTitle' | translate"
                  [rowActions]="enrollmentRowActions()"
                >
                  <ng-template glCell="status" let-e>
                    <span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(e.status)">{{ enrollmentStatusLabel(e.status) }}</span>
                  </ng-template>
                </gl-data-table>

                @if (actingEnrollment(); as e) {
                  <div class="master-data-page__form">
                    @if (actingType() === 'approve') {
                      <div class="master-data-page__card-title">{{ 'insurance.enrollments.approveTitle' | translate: { plan: e.planName } }}</div>
                      <p>{{ 'insurance.enrollments.approvingAs' | translate }} <strong>{{ myEmployeeName() ?? '—' }}</strong></p>
                      @if (!myEmployeeId()) {
                        <p>{{ 'insurance.enrollments.approverNotLinked' | translate }}</p>
                      }
                      <div class="eval-page__row">
                        <gl-input
                          [label]="'insurance.enrollments.cardNumber' | translate"
                          [(ngModel)]="cardNumberInput"
                          [ngModelOptions]="{ standalone: true }"
                          [placeholder]="'insurance.optionalPlaceholder' | translate"
                        />
                      </div>
                      <div class="master-data-page__form-actions">
                        <gl-button variant="secondary" (pressed)="cancelAction()">{{ 'common.cancel' | translate }}</gl-button>
                        <gl-button [disabled]="!myEmployeeId()" [loading]="actionLoading()" (pressed)="confirmApprove()">
                          {{ 'insurance.enrollments.confirmApproval' | translate }}
                        </gl-button>
                      </div>
                    }
                    @if (actingType() === 'reject') {
                      <div class="master-data-page__card-title">{{ 'insurance.enrollments.rejectTitle' | translate: { plan: e.planName } }}</div>
                      <gl-input [multiline]="true" [label]="'insurance.enrollments.reason' | translate" [(ngModel)]="rejectReasonInput" [ngModelOptions]="{ standalone: true }" [required]="true" />
                      <div class="master-data-page__form-actions">
                        <gl-button variant="secondary" (pressed)="cancelAction()">{{ 'common.cancel' | translate }}</gl-button>
                        <gl-button variant="danger" [disabled]="!rejectReasonInput" [loading]="actionLoading()" (pressed)="confirmReject()">
                          {{ 'insurance.enrollments.confirmRejection' | translate }}
                        </gl-button>
                      </div>
                    }
                    @if (actingType() === 'terminate') {
                      <div class="master-data-page__card-title">{{ 'insurance.enrollments.terminateTitle' | translate: { plan: e.planName } }}</div>
                      <div class="eval-page__row">
                        <gl-input
                          [label]="'insurance.enrollments.endDate' | translate"
                          type="date"
                          placeholder="YYYY-MM-DD"
                          [(ngModel)]="terminateEndDateInput"
                          [ngModelOptions]="{ standalone: true }"
                        />
                        <gl-input [multiline]="true"
                          [label]="'insurance.enrollments.reason' | translate"
                          [(ngModel)]="terminateReasonInput"
                          [ngModelOptions]="{ standalone: true }"
                          [placeholder]="'insurance.optionalPlaceholder' | translate"
                        />
                      </div>
                      <div class="master-data-page__form-actions">
                        <gl-button variant="secondary" (pressed)="cancelAction()">{{ 'common.cancel' | translate }}</gl-button>
                        <gl-button variant="danger" [disabled]="!terminateEndDateInput" [loading]="actionLoading()" (pressed)="confirmTerminate()">
                          {{ 'insurance.enrollments.confirmTermination' | translate }}
                        </gl-button>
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
  private readonly essService = inject(EssService);
  private readonly dependentService = inject(EmployeeDependentService);
  private readonly toastService = inject(ToastService);
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;
  protected readonly activeTab = signal<InsuranceTab>('providers');
  protected readonly coverageTypes = computed(() => {
    this.translate.currentLang();
    return INSURANCE_COVERAGE_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`insurance.coverageTypes.${t.translationKey}`) }));
  });
  protected readonly coverageTypeFieldOptions = computed<readonly FieldOption[]>(() => this.coverageTypes().map((t) => ({ id: String(t.value), label: t.label })));

  protected readonly providers = signal<InsuranceProvider[]>([]);
  protected readonly providerFieldOptions = computed<readonly FieldOption[]>(() => this.providers().map((p) => ({ id: p.id, label: p.name })));
  protected readonly creatingProvider = signal(false);

  protected readonly providerColumns = computed<DataTableColumn<InsuranceProvider>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'contact', header: this.translate.instant('insurance.providers.columnContact'), cell: (row) => row.contactInfo ?? '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly providerRowActions = computed<DataTableRowAction<InsuranceProvider>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-power-off', label: this.translate.instant('common.deactivate'), visible: (row) => row.isActive, onClick: (row) => this.toggleProviderActive(row) },
      { icon: 'pi pi-check-circle', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleProviderActive(row) },
    ];
  });

  protected readonly plans = signal<InsurancePlan[]>([]);
  protected readonly planOptions = computed(() => this.plans().map((p) => ({ label: `${p.providerName} — ${p.name}`, value: p.id })));
  protected readonly planFieldOptions = computed<readonly FieldOption[]>(() => this.plans().map((p) => ({ id: p.id, label: `${p.providerName} — ${p.name}` })));
  protected readonly creatingPlan = signal(false);

  protected readonly planColumns = computed<DataTableColumn<InsurancePlan>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'provider', header: this.translate.instant('insurance.plans.columnProvider'), cell: (row) => row.providerName },
      { key: 'coverage', header: this.translate.instant('insurance.plans.columnCoverage'), cell: (row) => this.coverageTypeLabel(row.coverageType) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly planRowActions = computed<DataTableRowAction<InsurancePlan>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-power-off', label: this.translate.instant('common.deactivate'), visible: (row) => row.isActive, onClick: (row) => this.togglePlanActive(row) },
      { icon: 'pi pi-check-circle', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.togglePlanActive(row) },
    ];
  });

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly dependents = signal<EmployeeDependent[]>([]);
  protected readonly enrollments = signal<InsuranceEnrollment[]>([]);
  protected readonly enrolling = signal(false);

  protected readonly enrollmentColumns = computed<DataTableColumn<InsuranceEnrollment>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'plan', header: this.translate.instant('insurance.enrollments.columnPlan'), alwaysVisible: true, cell: (row) => row.planName },
      { key: 'coverage', header: this.translate.instant('insurance.enrollments.columnCoverage'), cell: (row) => this.coverageTypeLabel(row.coverageType) },
      { key: 'start', header: this.translate.instant('insurance.enrollments.columnStart'), cell: (row) => row.startDate },
      { key: 'card', header: this.translate.instant('insurance.enrollments.columnCard'), cell: (row) => row.cardNumber ?? '—' },
      { key: 'dependents', header: this.translate.instant('insurance.enrollments.columnDependents'), cell: (row) => (row.dependentNames.length > 0 ? row.dependentNames.join(', ') : '—') },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly enrollmentRowActions = computed<DataTableRowAction<InsuranceEnrollment>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-check', label: this.translate.instant('insurance.enrollments.approve'), severity: 'success', visible: (row) => row.status === 'PendingApproval', onClick: (row) => this.startAction(row, 'approve') },
      { icon: 'pi pi-times', label: this.translate.instant('insurance.enrollments.reject'), severity: 'danger', visible: (row) => row.status === 'PendingApproval', onClick: (row) => this.startAction(row, 'reject') },
      { icon: 'pi pi-ban', label: this.translate.instant('insurance.enrollments.terminate'), severity: 'danger', visible: (row) => row.status === 'Approved', onClick: (row) => this.startAction(row, 'terminate') },
    ];
  });

  protected selectedEmployeeIdInput: string | null = null;
  protected selectedDependentIds: string[] = [];

  protected readonly actingEnrollment = signal<InsuranceEnrollment | null>(null);
  protected readonly actingType = signal<EnrollmentActionType | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly myEmployeeId = signal<string | null>(null);
  protected readonly myEmployeeName = signal<string | null>(null);
  protected cardNumberInput = '';
  protected rejectReasonInput = '';
  protected terminateEndDateInput = '';
  protected terminateReasonInput = '';

  private static readonly PROVIDER_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'contactInfo', fieldType: 'text' },
  ];
  private static readonly PLAN_FIELDS: readonly FieldDefinition[] = [
    { key: 'insuranceProviderId', fieldType: 'select', required: true },
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'coverageType', fieldType: 'select' },
    { key: 'defaultEmployeeContribution', fieldType: 'number', required: true },
    { key: 'defaultEmployerContribution', fieldType: 'number', required: true },
    { key: 'coverageDetails', fieldType: 'textarea' },
  ];
  private static readonly ENROLL_FIELDS: readonly FieldDefinition[] = [
    { key: 'insurancePlanId', fieldType: 'select', required: true },
    { key: 'startDate', fieldType: 'date', required: true },
    { key: 'employeeContribution', fieldType: 'number', required: true },
    { key: 'employerContribution', fieldType: 'number', required: true },
  ];

  protected readonly providerForm = buildFormGroup({ id: 'insurance-provider', fields: InsurancePage.PROVIDER_FIELDS });
  protected readonly providerFormState = trackFormInstanceState(this.providerForm);

  protected readonly providerFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'insurance-provider',
      fields: [
        { ...InsurancePage.PROVIDER_FIELDS[0], label: this.translate.instant('common.code') },
        { ...InsurancePage.PROVIDER_FIELDS[1], label: this.translate.instant('common.name') },
        { ...InsurancePage.PROVIDER_FIELDS[2], label: this.translate.instant('insurance.providers.contactInfo'), props: { placeholder: this.translate.instant('insurance.optionalPlaceholder') } },
      ],
    };
  });

  protected readonly planForm = buildFormGroup({ id: 'insurance-plan', fields: InsurancePage.PLAN_FIELDS }, { coverageType: '0', defaultEmployeeContribution: 0, defaultEmployerContribution: 0 });
  protected readonly planFormState = trackFormInstanceState(this.planForm);

  protected readonly planFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'insurance-plan',
      fields: [
        { ...InsurancePage.PLAN_FIELDS[0], label: this.translate.instant('insurance.plans.provider'), props: { options: this.providerFieldOptions(), placeholder: this.translate.instant('insurance.plans.selectProvider') } },
        { ...InsurancePage.PLAN_FIELDS[1], label: this.translate.instant('common.code') },
        { ...InsurancePage.PLAN_FIELDS[2], label: this.translate.instant('common.name') },
        { ...InsurancePage.PLAN_FIELDS[3], label: this.translate.instant('insurance.plans.coverageType'), props: { options: this.coverageTypeFieldOptions() } },
        { ...InsurancePage.PLAN_FIELDS[4], label: this.translate.instant('insurance.plans.defaultEmployeeContribution') },
        { ...InsurancePage.PLAN_FIELDS[5], label: this.translate.instant('insurance.plans.defaultEmployerContribution') },
        { ...InsurancePage.PLAN_FIELDS[6], label: this.translate.instant('insurance.plans.coverageDetails'), props: { placeholder: this.translate.instant('insurance.optionalPlaceholder') } },
      ],
    };
  });

  protected readonly enrollForm = buildFormGroup({ id: 'insurance-enrollment', fields: InsurancePage.ENROLL_FIELDS }, { employeeContribution: 0, employerContribution: 0 });
  protected readonly enrollFormState = trackFormInstanceState(this.enrollForm);

  protected readonly enrollFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'insurance-enrollment',
      fields: [
        { ...InsurancePage.ENROLL_FIELDS[0], label: this.translate.instant('insurance.enrollments.plan'), props: { options: this.planFieldOptions(), placeholder: this.translate.instant('insurance.enrollments.selectPlan') } },
        { ...InsurancePage.ENROLL_FIELDS[1], label: this.translate.instant('insurance.enrollments.startDate') },
        { ...InsurancePage.ENROLL_FIELDS[2], label: this.translate.instant('insurance.enrollments.employeeContribution') },
        { ...InsurancePage.ENROLL_FIELDS[3], label: this.translate.instant('insurance.enrollments.employerContribution') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.essService.getProfile().subscribe({
      next: (me) => {
        this.myEmployeeId.set(me.id);
        this.myEmployeeName.set(me.fullName);
      },
      error: () => {
        this.myEmployeeId.set(null);
        this.myEmployeeName.set(null);
      },
    });
    this.loadProviders();
    this.loadPlans();
  }

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as InsuranceTab);
    }
  }

  protected coverageTypeLabel(name: string): string {
    const type = INSURANCE_COVERAGE_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`insurance.coverageTypes.${type.translationKey}`) : name;
  }

  protected enrollmentStatusLabel(status: string): string {
    const s = INSURANCE_ENROLLMENT_STATUSES.find((t) => t.name === status);
    return s ? this.translate.instant(`insurance.enrollmentStatuses.${s.translationKey}`) : status;
  }

  protected createProvider(): void {
    if (this.providerForm.invalid) {
      return;
    }

    const value = this.providerForm.getRawValue();
    this.creatingProvider.set(true);

    this.insuranceService.createProvider({ ...value, contactInfo: value.contactInfo || null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('insurance.providers.toast.created'));
        this.providerForm.reset({ contactInfo: '' });
        this.creatingProvider.set(false);
        this.loadProviders();
      },
      error: () => {
        this.toastService.error(this.translate.instant('insurance.providers.toast.createFailed'));
        this.creatingProvider.set(false);
      },
    });
  }

  protected toggleProviderActive(provider: InsuranceProvider): void {
    const nextActive = !provider.isActive;

    this.insuranceService.setProviderActive(provider.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'insurance.providers.toast.activated' : 'insurance.providers.toast.deactivated'));
        this.loadProviders();
      },
      error: () => this.toastService.error(this.translate.instant('insurance.providers.toast.updateStatusFailed')),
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
      .createPlan(
        { ...value, insuranceProviderId: value.insuranceProviderId, coverageType: Number(value.coverageType), coverageDetails: value.coverageDetails || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('insurance.plans.toast.created'));
          this.planForm.reset({ coverageType: '0', defaultEmployeeContribution: 0, defaultEmployerContribution: 0, coverageDetails: '' });
          this.creatingPlan.set(false);
          this.loadPlans();
        },
        error: () => {
          this.toastService.error(this.translate.instant('insurance.plans.toast.createFailed'));
          this.creatingPlan.set(false);
        },
      });
  }

  protected togglePlanActive(plan: InsurancePlan): void {
    const nextActive = !plan.isActive;

    this.insuranceService.setPlanActive(plan.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'insurance.plans.toast.activated' : 'insurance.plans.toast.deactivated'));
        this.loadPlans();
      },
      error: () => this.toastService.error(this.translate.instant('insurance.plans.toast.updateStatusFailed')),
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
          this.toastService.success(this.translate.instant('insurance.enrollments.toast.enrolled'));
          this.enrollForm.reset({ employeeContribution: 0, employerContribution: 0 });
          this.selectedDependentIds = [];
          this.enrolling.set(false);
          this.loadEnrollments();
        },
        error: () => {
          this.toastService.error(this.translate.instant('insurance.enrollments.toast.enrollFailed'));
          this.enrolling.set(false);
        },
      });
  }

  protected startAction(enrollment: InsuranceEnrollment, type: EnrollmentActionType): void {
    this.actingEnrollment.set(enrollment);
    this.actingType.set(type);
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
    const approverId = this.myEmployeeId();

    if (!enrollment || !approverId) {
      return;
    }

    this.actionLoading.set(true);

    this.insuranceService.approveEnrollment(enrollment.id, approverId, this.cardNumberInput || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('insurance.enrollments.toast.approved'));
        this.actionLoading.set(false);
        this.cancelAction();
        this.loadEnrollments();
      },
      error: () => {
        this.toastService.error(this.translate.instant('insurance.enrollments.toast.actionInvalid'));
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
        this.toastService.success(this.translate.instant('insurance.enrollments.toast.rejected'));
        this.actionLoading.set(false);
        this.cancelAction();
        this.loadEnrollments();
      },
      error: () => {
        this.toastService.error(this.translate.instant('insurance.enrollments.toast.actionInvalid'));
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
        this.toastService.success(this.translate.instant('insurance.enrollments.toast.terminated'));
        this.actionLoading.set(false);
        this.cancelAction();
        this.loadEnrollments();
      },
      error: () => {
        this.toastService.error(this.translate.instant('insurance.enrollments.toast.actionInvalid'));
        this.actionLoading.set(false);
      },
    });
  }
}
