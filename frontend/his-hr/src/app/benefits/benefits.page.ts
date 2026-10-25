import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableComponent, InputComponent, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { EmployeeDependent } from '../employee-dependents/employee-dependents.models';
import { EmployeeDependentService } from '../employee-dependents/employee-dependents.service';
import { BENEFIT_ENROLLMENT_STATUSES, BENEFIT_PLAN_TYPES, BenefitEnrollment, BenefitPlan } from './benefits.models';
import { BenefitsService } from './benefits.service';

type BenefitsTab = 'plans' | 'enrollments';

@Component({
  selector: 'his-hr-benefits-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DataTableComponent,
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TabsModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'benefits.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="plans">{{ 'benefits.tabs.plans' | translate }}</p-tab>
            <p-tab value="enrollments">{{ 'benefits.tabs.enrollments' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'plans') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'benefits.plans.newTitle' | translate }}</h2>

              <form [formGroup]="planForm" (ngSubmit)="createPlan()" class="master-data-page__form">
                <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" />
                <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" />
                <label class="master-data-page__field" for="plan-type">
                  {{ 'benefits.plans.planType' | translate }}
                  <p-select
                    inputId="plan-type"
                    formControlName="planType"
                    [options]="planTypes()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <div class="eval-page__row">
                  <gl-input [label]="'benefits.plans.employerCost' | translate" type="number" formControlName="employerCost" [required]="true" />
                  <gl-input [label]="'benefits.plans.employeeCost' | translate" type="number" formControlName="employeeCost" [required]="true" />
                </div>
                <gl-input [label]="'benefits.plans.description' | translate" formControlName="description" [placeholder]="'benefits.optionalPlaceholder' | translate" />
                <label class="master-data-page__toggle" for="plan-allows-dependents">
                  <p-checkbox inputId="plan-allows-dependents" [binary]="true" formControlName="allowsDependents" />
                  {{ 'benefits.plans.allowsDependents' | translate }}
                </label>
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingPlan()" [disabled]="planForm.invalid" (pressed)="createPlan()">{{ 'benefits.plans.addButton' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="plans()"
                [columns]="planColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'benefits.plans.listTitle' | translate"
                [rowActions]="planRowActions()"
              />
            </section>
          </div>
        }

        @if (activeTab() === 'enrollments') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'benefits.enrollments.employeeCardTitle' | translate }}</h2>
            <label class="master-data-page__field" for="enrollment-employee">
              {{ 'benefits.enrollments.employee' | translate }}
              <p-select
                inputId="enrollment-employee"
                [(ngModel)]="selectedEmployeeIdInput"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="onEmployeeChange()"
                [options]="employeeOptions()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'benefits.enrollments.selectEmployee' | translate"
                [showClear]="true"
                [filter]="true"
                fluid
              />
            </label>
          </section>

          @if (selectedEmployeeIdInput) {
            <div class="master-data-page__grid">
              <section class="master-data-page__card">
                <h2 class="master-data-page__card-title">{{ 'benefits.enrollments.newTitle' | translate }}</h2>

                <form [formGroup]="enrollForm" (ngSubmit)="enroll()" class="master-data-page__form">
                  <label class="master-data-page__field" for="enrollment-plan">
                    {{ 'benefits.enrollments.plan' | translate }} <span aria-hidden="true">*</span>
                    <p-select
                      inputId="enrollment-plan"
                      formControlName="benefitPlanId"
                      [options]="planOptions()"
                      optionLabel="label"
                      optionValue="value"
                      [placeholder]="'benefits.enrollments.selectPlan' | translate"
                      fluid
                    />
                  </label>
                  <label class="master-data-page__field" for="enrollment-dependent">
                    {{ 'benefits.enrollments.dependentOptional' | translate }}
                    <p-select
                      inputId="enrollment-dependent"
                      formControlName="dependentId"
                      [options]="dependentOptions()"
                      optionLabel="label"
                      optionValue="value"
                      [placeholder]="'benefits.enrollments.noneOption' | translate"
                      [showClear]="true"
                      fluid
                    />
                  </label>
                  <gl-input [label]="'benefits.enrollments.effectiveFrom' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="effectiveFrom" [required]="true" />
                  <div class="eval-page__row">
                    <gl-input
                      [label]="'benefits.enrollments.employerCostOverride' | translate"
                      type="number"
                      formControlName="employerCostOverride"
                      [placeholder]="'benefits.optionalPlaceholder' | translate"
                    />
                    <gl-input
                      [label]="'benefits.enrollments.employeeCostOverride' | translate"
                      type="number"
                      formControlName="employeeCostOverride"
                      [placeholder]="'benefits.optionalPlaceholder' | translate"
                    />
                  </div>
                  <div class="master-data-page__form-actions">
                    <gl-button [loading]="enrolling()" [disabled]="enrollForm.invalid" (pressed)="enroll()">{{ 'benefits.enrollments.enrollButton' | translate }}</gl-button>
                  </div>
                </form>
              </section>

              <section class="master-data-page__card">
                <gl-data-table
                  [items]="enrollments()"
                  [columns]="enrollmentColumns()"
                  [lazy]="false"
                  [rowKey]="'id'"
                  [title]="'benefits.enrollments.listTitle' | translate"
                  [rowActions]="enrollmentRowActions()"
                />

                @if (terminatingEnrollment(); as t) {
                  <div class="master-data-page__form">
                    <div class="master-data-page__card-title">{{ 'benefits.enrollments.terminateTitle' | translate: { plan: t.benefitPlanName } }}</div>
                    <div class="eval-page__row">
                      <gl-input
                        [label]="'benefits.enrollments.effectiveTo' | translate"
                        type="date"
                        placeholder="YYYY-MM-DD"
                        [(ngModel)]="terminateEffectiveToInput"
                        [ngModelOptions]="{ standalone: true }"
                      />
                      <gl-input
                        [label]="'benefits.enrollments.reason' | translate"
                        [(ngModel)]="terminateReasonInput"
                        [ngModelOptions]="{ standalone: true }"
                        [placeholder]="'benefits.optionalPlaceholder' | translate"
                      />
                    </div>
                    <div class="master-data-page__form-actions">
                      <gl-button variant="secondary" (pressed)="terminatingEnrollment.set(null)">{{ 'common.cancel' | translate }}</gl-button>
                      <gl-button variant="danger" [disabled]="!terminateEffectiveToInput" [loading]="terminating()" (pressed)="confirmTerminate()">
                        {{ 'benefits.enrollments.confirmTermination' | translate }}
                      </gl-button>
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
  protected readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<BenefitsTab>('plans');
  protected readonly planTypes = computed(() => {
    this.translate.currentLang();
    return BENEFIT_PLAN_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`benefits.planTypes.${t.translationKey}`) }));
  });

  protected readonly plans = signal<BenefitPlan[]>([]);
  protected readonly planOptions = computed(() => this.plans().map((p) => ({ label: `${p.code} — ${p.name}`, value: p.id })));
  protected readonly creatingPlan = signal(false);

  protected readonly planColumns = computed<DataTableColumn<BenefitPlan>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.planTypeLabel(row.planType) },
      { key: 'employerCost', header: this.translate.instant('benefits.plans.employerCost'), cell: (row) => String(row.employerCost) },
      { key: 'employeeCost', header: this.translate.instant('benefits.plans.employeeCost'), cell: (row) => String(row.employeeCost) },
      {
        key: 'status',
        header: this.translate.instant('common.status'),
        cell: (row) => this.translate.instant(row.isActive ? 'common.active' : 'common.inactive'),
      },
    ];
  });

  protected readonly planRowActions = computed<DataTableRowAction<BenefitPlan>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-check-circle',
        label: this.translate.instant('common.activate'),
        visible: (row) => !row.isActive,
        onClick: (row) => this.togglePlanActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger',
        visible: (row) => row.isActive,
        onClick: (row) => this.togglePlanActive(row),
      },
    ];
  });

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly dependents = signal<EmployeeDependent[]>([]);
  protected readonly dependentOptions = computed(() => this.dependents().map((d) => ({ label: `${d.fullName} (${d.relationship})`, value: d.id })));
  protected readonly enrollments = signal<BenefitEnrollment[]>([]);
  protected readonly enrolling = signal(false);

  protected readonly enrollmentColumns = computed<DataTableColumn<BenefitEnrollment>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'plan', header: this.translate.instant('benefits.enrollments.columnPlan'), alwaysVisible: true, cell: (row) => row.benefitPlanName },
      { key: 'dependent', header: this.translate.instant('benefits.enrollments.columnDependent'), cell: (row) => row.dependentName ?? '—' },
      {
        key: 'effective',
        header: this.translate.instant('benefits.enrollments.columnEffective'),
        cell: (row) => (row.effectiveTo ? `${row.effectiveFrom} – ${row.effectiveTo}` : row.effectiveFrom),
      },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => this.enrollmentStatusLabel(row.status) },
    ];
  });

  protected readonly enrollmentRowActions = computed<DataTableRowAction<BenefitEnrollment>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-calendar-times',
        label: this.translate.instant('benefits.enrollments.terminate'),
        visible: (row) => row.status === 'Active',
        onClick: (row) => this.startTerminate(row),
      },
      {
        icon: 'pi pi-times',
        label: this.translate.instant('common.cancel'),
        severity: 'danger',
        visible: (row) => row.status === 'Active',
        onClick: (row) => this.cancelEnrollment(row),
      },
    ];
  });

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

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as BenefitsTab);
    }
  }

  protected planTypeLabel(name: string): string {
    const type = BENEFIT_PLAN_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`benefits.planTypes.${type.translationKey}`) : name;
  }

  protected enrollmentStatusLabel(status: string): string {
    const s = BENEFIT_ENROLLMENT_STATUSES.find((t) => t.name === status);
    return s ? this.translate.instant(`benefits.enrollmentStatuses.${s.translationKey}`) : status;
  }

  protected createPlan(): void {
    if (this.planForm.invalid) {
      return;
    }

    const value = this.planForm.getRawValue();
    this.creatingPlan.set(true);

    this.benefitsService.createPlan({ ...value, description: value.description || null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('benefits.plans.toast.created'));
        this.planForm.reset({ planType: 0, employerCost: 0, employeeCost: 0, description: '', allowsDependents: false });
        this.creatingPlan.set(false);
        this.loadPlans();
      },
      error: () => {
        this.toastService.error(this.translate.instant('benefits.plans.toast.createFailed'));
        this.creatingPlan.set(false);
      },
    });
  }

  protected togglePlanActive(plan: BenefitPlan): void {
    const nextActive = !plan.isActive;

    this.benefitsService.setPlanActive(plan.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'benefits.plans.toast.activated' : 'benefits.plans.toast.deactivated'));
        this.loadPlans();
      },
      error: () => this.toastService.error(this.translate.instant('benefits.plans.toast.updateStatusFailed')),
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
          this.toastService.success(this.translate.instant('benefits.enrollments.toast.enrolled'));
          this.enrollForm.reset({ dependentId: null, employerCostOverride: null, employeeCostOverride: null });
          this.enrolling.set(false);
          this.loadEnrollments();
        },
        error: () => {
          this.toastService.error(this.translate.instant('benefits.enrollments.toast.enrollFailed'));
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
        this.toastService.success(this.translate.instant('benefits.enrollments.toast.terminated'));
        this.terminatingEnrollment.set(null);
        this.terminating.set(false);
        this.loadEnrollments();
      },
      error: () => {
        this.toastService.error(this.translate.instant('benefits.enrollments.toast.terminateFailed'));
        this.terminating.set(false);
      },
    });
  }

  protected cancelEnrollment(enrollment: BenefitEnrollment): void {
    this.benefitsService.cancelEnrollment(enrollment.id, null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('benefits.enrollments.toast.cancelled'));
        this.loadEnrollments();
      },
      error: () => this.toastService.error(this.translate.instant('benefits.enrollments.toast.cancelFailed')),
    });
  }
}
