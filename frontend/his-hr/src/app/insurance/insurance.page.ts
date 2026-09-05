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
              <form [formGroup]="providerForm" (ngSubmit)="createProvider()" class="master-data-page__form">
                <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" />
                <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" />
                <gl-input [label]="'insurance.providers.contactInfo' | translate" formControlName="contactInfo" [placeholder]="'insurance.optionalPlaceholder' | translate" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingProvider()" [disabled]="providerForm.invalid" (pressed)="createProvider()">
                    {{ 'insurance.providers.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'insurance.providers.listTitle' | translate }}</h2>
              <p-table [value]="providers()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'insurance.providers.columnContact' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-p>
                  <tr>
                    <td class="master-data-page__code">{{ p.code }}</td>
                    <td>{{ p.name }}</td>
                    <td>{{ p.contactInfo ?? '—' }}</td>
                    <td><p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="(p.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleProviderActive(p)">{{ (p.isActive ? 'common.deactivate' : 'common.activate') | translate }}</gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="5" class="master-data-page__empty">{{ 'insurance.providers.empty' | translate }}</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }

        @if (activeTab() === 'plans') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'insurance.plans.newTitle' | translate }}</h2>
              <form [formGroup]="planForm" (ngSubmit)="createPlan()" class="master-data-page__form">
                <label class="master-data-page__field" for="insurance-plan-provider">
                  {{ 'insurance.plans.provider' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="insurance-plan-provider"
                    formControlName="insuranceProviderId"
                    [options]="providers()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'insurance.plans.selectProvider' | translate"
                    fluid
                  />
                </label>
                <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" />
                <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" />
                <label class="master-data-page__field" for="insurance-coverage-type">
                  {{ 'insurance.plans.coverageType' | translate }}
                  <p-select
                    inputId="insurance-coverage-type"
                    formControlName="coverageType"
                    [options]="coverageTypes()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>
                <div class="eval-page__row">
                  <gl-input [label]="'insurance.plans.defaultEmployeeContribution' | translate" type="number" formControlName="defaultEmployeeContribution" [required]="true" />
                  <gl-input [label]="'insurance.plans.defaultEmployerContribution' | translate" type="number" formControlName="defaultEmployerContribution" [required]="true" />
                </div>
                <gl-input [label]="'insurance.plans.coverageDetails' | translate" formControlName="coverageDetails" [placeholder]="'insurance.optionalPlaceholder' | translate" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingPlan()" [disabled]="planForm.invalid" (pressed)="createPlan()">{{ 'insurance.plans.addButton' | translate }}</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'insurance.plans.listTitle' | translate }}</h2>
              <p-table [value]="plans()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'insurance.plans.columnProvider' | translate }}</th>
                    <th>{{ 'insurance.plans.columnCoverage' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-p>
                  <tr>
                    <td class="master-data-page__code">{{ p.code }}</td>
                    <td>{{ p.name }}</td>
                    <td>{{ p.providerName }}</td>
                    <td>{{ coverageTypeLabel(p.coverageType) }}</td>
                    <td><p-tag [severity]="p.isActive ? 'success' : 'secondary'" [value]="(p.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="togglePlanActive(p)">{{ (p.isActive ? 'common.deactivate' : 'common.activate') | translate }}</gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="6" class="master-data-page__empty">{{ 'insurance.plans.empty' | translate }}</td></tr>
                </ng-template>
              </p-table>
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
                <form [formGroup]="enrollForm" (ngSubmit)="enroll()" class="master-data-page__form">
                  <label class="master-data-page__field" for="insurance-enrollment-plan">
                    {{ 'insurance.enrollments.plan' | translate }} <span aria-hidden="true">*</span>
                    <p-select
                      inputId="insurance-enrollment-plan"
                      formControlName="insurancePlanId"
                      [options]="planOptions()"
                      optionLabel="label"
                      optionValue="value"
                      [placeholder]="'insurance.enrollments.selectPlan' | translate"
                      fluid
                    />
                  </label>
                  <gl-input [label]="'insurance.enrollments.startDate' | translate" type="date" placeholder="YYYY-MM-DD" formControlName="startDate" [required]="true" />
                  <div class="eval-page__row">
                    <gl-input [label]="'insurance.enrollments.employeeContribution' | translate" type="number" formControlName="employeeContribution" [required]="true" />
                    <gl-input [label]="'insurance.enrollments.employerContribution' | translate" type="number" formControlName="employerContribution" [required]="true" />
                  </div>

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
                    <gl-button [loading]="enrolling()" [disabled]="enrollForm.invalid" (pressed)="enroll()">{{ 'insurance.enrollments.enrollButton' | translate }}</gl-button>
                  </div>
                </form>
              </section>

              <section class="master-data-page__card">
                <h2 class="master-data-page__card-title">{{ 'insurance.enrollments.listTitle' | translate }}</h2>
                <p-table [value]="enrollments()" [rowHover]="true">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'insurance.enrollments.columnPlan' | translate }}</th>
                      <th>{{ 'insurance.enrollments.columnCoverage' | translate }}</th>
                      <th>{{ 'insurance.enrollments.columnStart' | translate }}</th>
                      <th>{{ 'insurance.enrollments.columnCard' | translate }}</th>
                      <th>{{ 'insurance.enrollments.columnDependents' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-e>
                    <tr>
                      <td>{{ e.planName }}</td>
                      <td>{{ coverageTypeLabel(e.coverageType) }}</td>
                      <td>{{ e.startDate }}</td>
                      <td>{{ e.cardNumber ?? '—' }}</td>
                      <td>{{ e.dependentNames.length > 0 ? e.dependentNames.join(', ') : '—' }}</td>
                      <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(e.status)">{{ enrollmentStatusLabel(e.status) }}</span></td>
                      <td class="master-data-page__actions-col">
                        @if (e.status === 'PendingApproval') {
                          <gl-button variant="ghost" (pressed)="startAction(e, 'approve')">{{ 'insurance.enrollments.approve' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="startAction(e, 'reject')">{{ 'insurance.enrollments.reject' | translate }}</gl-button>
                        }
                        @if (e.status === 'Approved') {
                          <gl-button variant="ghost" (pressed)="startAction(e, 'terminate')">{{ 'insurance.enrollments.terminate' | translate }}</gl-button>
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr><td colspan="7" class="master-data-page__empty">{{ 'insurance.enrollments.empty' | translate }}</td></tr>
                  </ng-template>
                </p-table>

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
                      <gl-input [label]="'insurance.enrollments.reason' | translate" [(ngModel)]="rejectReasonInput" [ngModelOptions]="{ standalone: true }" [required]="true" />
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
                        <gl-input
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
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly badgeTone = statusBadgeTone;
  protected readonly activeTab = signal<InsuranceTab>('providers');
  protected readonly coverageTypes = computed(() => {
    this.translate.currentLang();
    return INSURANCE_COVERAGE_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`insurance.coverageTypes.${t.translationKey}`) }));
  });

  protected readonly providers = signal<InsuranceProvider[]>([]);
  protected readonly creatingProvider = signal(false);

  protected readonly plans = signal<InsurancePlan[]>([]);
  protected readonly planOptions = computed(() => this.plans().map((p) => ({ label: `${p.providerName} — ${p.name}`, value: p.id })));
  protected readonly creatingPlan = signal(false);

  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((e) => ({ label: `${e.employeeNumber} — ${e.fullName}`, value: e.id })));
  protected readonly dependents = signal<EmployeeDependent[]>([]);
  protected readonly enrollments = signal<InsuranceEnrollment[]>([]);
  protected readonly enrolling = signal(false);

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
      .createPlan({ ...value, insuranceProviderId: value.insuranceProviderId, coverageDetails: value.coverageDetails || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('insurance.plans.toast.created'));
          this.planForm.reset({ coverageType: 0, defaultEmployeeContribution: 0, defaultEmployerContribution: 0, coverageDetails: '' });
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
