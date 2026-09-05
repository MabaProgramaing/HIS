import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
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
              <h2 class="master-data-page__card-title">{{ 'benefits.plans.listTitle' | translate }}</h2>
              <p-table [value]="plans()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'common.type' | translate }}</th>
                    <th>{{ 'benefits.plans.employerCost' | translate }}</th>
                    <th>{{ 'benefits.plans.employeeCost' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-p>
                  <tr>
                    <td class="master-data-page__code">{{ p.code }}</td>
                    <td>{{ p.name }}</td>
                    <td>{{ planTypeLabel(p.planType) }}</td>
                    <td>{{ p.employerCost }}</td>
                    <td>{{ p.employeeCost }}</td>
                    <td><p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="(p.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="togglePlanActive(p)">{{ (p.isActive ? 'common.deactivate' : 'common.activate') | translate }}</gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="7" class="master-data-page__empty">{{ 'benefits.plans.empty' | translate }}</td></tr>
                </ng-template>
              </p-table>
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
                <h2 class="master-data-page__card-title">{{ 'benefits.enrollments.listTitle' | translate }}</h2>
                <p-table [value]="enrollments()" [rowHover]="true">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'benefits.enrollments.columnPlan' | translate }}</th>
                      <th>{{ 'benefits.enrollments.columnDependent' | translate }}</th>
                      <th>{{ 'benefits.enrollments.columnEffective' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-e>
                    <tr>
                      <td>{{ e.benefitPlanName }}</td>
                      <td>{{ e.dependentName ?? '—' }}</td>
                      <td>{{ e.effectiveFrom }}@if (e.effectiveTo) { – {{ e.effectiveTo }} }</td>
                      <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(e.status)">{{ enrollmentStatusLabel(e.status) }}</span></td>
                      <td class="master-data-page__actions-col">
                        @if (e.status === 'Active') {
                          <gl-button variant="ghost" (pressed)="startTerminate(e)">{{ 'benefits.enrollments.terminate' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="cancelEnrollment(e)">{{ 'common.cancel' | translate }}</gl-button>
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr><td colspan="5" class="master-data-page__empty">{{ 'benefits.enrollments.empty' | translate }}</td></tr>
                  </ng-template>
                </p-table>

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

  protected readonly badgeTone = statusBadgeTone;
  protected readonly activeTab = signal<BenefitsTab>('plans');
  protected readonly planTypes = computed(() => {
    this.translate.currentLang();
    return BENEFIT_PLAN_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`benefits.planTypes.${t.translationKey}`) }));
  });

  protected readonly plans = signal<BenefitPlan[]>([]);
  protected readonly planOptions = computed(() => this.plans().map((p) => ({ label: `${p.code} — ${p.name}`, value: p.id })));
  protected readonly creatingPlan = signal(false);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly dependents = signal<EmployeeDependent[]>([]);
  protected readonly dependentOptions = computed(() => this.dependents().map((d) => ({ label: `${d.fullName} (${d.relationship})`, value: d.id })));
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
