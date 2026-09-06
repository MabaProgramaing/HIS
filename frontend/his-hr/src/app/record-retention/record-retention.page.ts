import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { Observable } from 'rxjs';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { Facility } from '../facilities/facility.models';
import { FacilityService } from '../facilities/facility.service';
import { LegalHold } from './legal-hold.models';
import { LegalHoldService } from './legal-hold.service';
import { RECORD_RETENTION_CATEGORIES, RecordRetentionPolicy, RetentionComplianceRecord } from './record-retention-policy.models';
import { RecordRetentionPolicyService } from './record-retention-policy.service';

type RecordRetentionTab = 'policies' | 'legalHolds' | 'complianceReview';

@Component({
  selector: 'his-hr-record-retention-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, SelectModule, TableModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'recordRetention.title' | translate }}</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'policies'"
            [attr.aria-selected]="activeTab() === 'policies'"
            (click)="activeTab.set('policies')"
          >
            <i class="pi pi-book" aria-hidden="true"></i>
            {{ 'recordRetention.tabs.policies' | translate }}
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'legalHolds'"
            [attr.aria-selected]="activeTab() === 'legalHolds'"
            (click)="activeTab.set('legalHolds')"
          >
            <i class="pi pi-lock" aria-hidden="true"></i>
            {{ 'recordRetention.tabs.legalHolds' | translate }}
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'complianceReview'"
            [attr.aria-selected]="activeTab() === 'complianceReview'"
            (click)="activeTab.set('complianceReview')"
          >
            <i class="pi pi-shield" aria-hidden="true"></i>
            {{ 'recordRetention.tabs.complianceReview' | translate }}
          </button>
        </div>

        @if (activeTab() === 'policies') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">
                {{ (editingPolicyId() ? 'recordRetention.policies.editTitle' : 'recordRetention.policies.newTitle') | translate }}
              </h2>

              <form [formGroup]="policyForm" (ngSubmit)="savePolicy()" class="master-data-page__form">
                <label class="master-data-page__field" for="retention-category">
                  {{ 'recordRetention.policies.category' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="retention-category"
                    formControlName="category"
                    [options]="categoryOptions()"
                    optionLabel="label"
                    optionValue="value"
                    fluid
                  />
                </label>

                <label class="master-data-page__field">
                  {{ 'common.facility' | translate }}
                  <select class="master-data-page__select" formControlName="facilityId" [disabled]="!!editingPolicyId()">
                    <option [ngValue]="null">{{ 'recordRetention.policies.allFacilitiesGlobal' | translate }}</option>
                    @for (facility of facilities(); track facility.id) {
                      <option [ngValue]="facility.id">{{ facility.name }}</option>
                    }
                  </select>
                </label>

                <gl-input
                  type="number"
                  [label]="'recordRetention.policies.retentionYears' | translate"
                  formControlName="retentionYears"
                  [required]="true"
                />
                <gl-input
                  [label]="'recordRetention.policies.effectiveFrom' | translate"
                  type="date"
                  placeholder="YYYY-MM-DD"
                  formControlName="effectiveFrom"
                  [required]="true"
                />

                <div class="master-data-page__form-actions">
                  @if (editingPolicyId()) {
                    <gl-button type="button" variant="secondary" (pressed)="cancelEditPolicy()">{{ 'common.cancel' | translate }}</gl-button>
                  }
                  <gl-button [loading]="savingPolicy()" [disabled]="policyForm.invalid" (pressed)="savePolicy()">
                    {{ (editingPolicyId() ? 'recordRetention.policies.reviseButton' : 'common.create') | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'recordRetention.policies.listTitle' | translate }}</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactivePolicies()" (change)="toggleShowInactivePolicies()" />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>

              @if (policies().length === 0) {
                <p class="master-data-page__empty">{{ 'recordRetention.policies.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>{{ 'recordRetention.policies.category' | translate }}</th>
                        <th>{{ 'common.facility' | translate }}</th>
                        <th>{{ 'recordRetention.policies.retentionYears' | translate }}</th>
                        <th>{{ 'recordRetention.policies.effectiveFrom' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (policy of policies(); track policy.id) {
                        <tr (click)="editPolicy(policy)" class="master-data-page__row">
                          <td>{{ 'recordRetention.categories.' + policy.category | translate }}</td>
                          <td>{{ policy.facilityName ?? ('recordRetention.policies.allFacilities' | translate) }}</td>
                          <td>{{ policy.retentionYears }}</td>
                          <td>{{ policy.effectiveFrom }}</td>
                          <td>{{ (policy.isActive ? 'common.active' : 'common.inactive') | translate }}</td>
                          <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                            <gl-button variant="ghost" (pressed)="togglePolicyActive(policy)">
                              {{ (policy.isActive ? 'common.deactivate' : 'common.activate') | translate }}
                            </gl-button>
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

        @if (activeTab() === 'legalHolds') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'recordRetention.legalHolds.newTitle' | translate }}</h2>

              <form [formGroup]="holdForm" (ngSubmit)="placeHold()" class="master-data-page__form">
                <label class="master-data-page__field" for="hold-employee-id">
                  {{ 'recordRetention.legalHolds.employee' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="hold-employee-id"
                    formControlName="employeeId"
                    [options]="employeeOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'recordRetention.legalHolds.selectEmployee' | translate"
                    [filter]="true"
                    fluid
                  />
                </label>

                <gl-input [label]="'recordRetention.legalHolds.reason' | translate" formControlName="reason" [required]="true" />
                <gl-input [label]="'recordRetention.legalHolds.caseReference' | translate" formControlName="caseReference" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="placingHold()" [disabled]="holdForm.invalid" (pressed)="placeHold()">
                    {{ 'recordRetention.legalHolds.placeButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'recordRetention.legalHolds.listTitle' | translate }}</h2>
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showLiftedHolds()" (change)="toggleShowLiftedHolds()" />
                  {{ 'recordRetention.legalHolds.showLifted' | translate }}
                </label>
              </div>

              @if (holds().length === 0) {
                <p class="master-data-page__empty">{{ 'recordRetention.legalHolds.empty' | translate }}</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>{{ 'recordRetention.legalHolds.employee' | translate }}</th>
                        <th>{{ 'recordRetention.legalHolds.reason' | translate }}</th>
                        <th>{{ 'recordRetention.legalHolds.caseReference' | translate }}</th>
                        <th>{{ 'recordRetention.legalHolds.placedAt' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (hold of holds(); track hold.id) {
                        <tr>
                          <td>{{ hold.employeeName }}</td>
                          <td>{{ hold.reason }}</td>
                          <td>{{ hold.caseReference ?? '—' }}</td>
                          <td>{{ dateOnly(hold.placedAt) }}</td>
                          <td>{{ (hold.isActive ? 'recordRetention.legalHolds.active' : 'recordRetention.legalHolds.lifted') | translate }}</td>
                          <td class="master-data-page__actions-col">
                            @if (hold.isActive) {
                              <gl-button variant="ghost" (pressed)="liftHold(hold)">{{ 'recordRetention.legalHolds.liftButton' | translate }}</gl-button>
                            }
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

        @if (activeTab() === 'complianceReview') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'recordRetention.complianceReview.title' | translate }}</h2>
            <p class="master-data-page__hint">{{ 'recordRetention.complianceReview.intro' | translate }}</p>

            @if (complianceRecords().length === 0) {
              <p class="master-data-page__empty">{{ 'recordRetention.complianceReview.empty' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'recordRetention.legalHolds.employee' | translate }}</th>
                      <th>{{ 'recordRetention.complianceReview.lastWorkingDate' | translate }}</th>
                      <th>{{ 'recordRetention.policies.retentionYears' | translate }}</th>
                      <th>{{ 'recordRetention.complianceReview.retentionExpiresOn' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (record of complianceRecords(); track record.employeeId) {
                      <tr>
                        <td>{{ record.employeeName }}</td>
                        <td>{{ record.lastWorkingDate }}</td>
                        <td>{{ record.retentionYears }}</td>
                        <td>{{ record.retentionExpiresOn }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrls: ['../privileges/privileges.page.scss', '../multi-hospital-settings/multi-hospital-settings.page.scss'],
})
export class RecordRetentionPage {
  private readonly policyService = inject(RecordRetentionPolicyService);
  private readonly legalHoldService = inject(LegalHoldService);
  private readonly facilityService = inject(FacilityService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<RecordRetentionTab>('policies');

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));

  protected readonly categoryOptions = computed(() => {
    this.translate.currentLang();
    return RECORD_RETENTION_CATEGORIES.map((c) => ({ value: c.value, label: this.translate.instant(`recordRetention.categories.${c.name}`) }));
  });

  protected readonly policies = signal<RecordRetentionPolicy[]>([]);
  protected readonly showInactivePolicies = signal(false);
  protected readonly savingPolicy = signal(false);
  protected readonly editingPolicyId = signal<string | null>(null);

  protected readonly policyForm = this.formBuilder.nonNullable.group({
    category: [1, Validators.required],
    facilityId: [null as string | null],
    retentionYears: [7, [Validators.required, Validators.min(1)]],
    effectiveFrom: ['', Validators.required],
  });

  protected readonly holds = signal<LegalHold[]>([]);
  protected readonly showLiftedHolds = signal(false);
  protected readonly placingHold = signal(false);

  protected readonly holdForm = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    reason: ['', Validators.required],
    caseReference: [''],
  });

  protected readonly complianceRecords = signal<RetentionComplianceRecord[]>([]);

  constructor() {
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadPolicies();
    this.loadHolds();
    this.loadComplianceRecords();
  }

  protected editPolicy(policy: RecordRetentionPolicy): void {
    this.editingPolicyId.set(policy.id);
    this.policyForm.patchValue({
      category: RECORD_RETENTION_CATEGORIES.find((c) => c.name === policy.category)?.value ?? 1,
      facilityId: policy.facilityId,
      retentionYears: policy.retentionYears,
      effectiveFrom: '',
    });
    this.policyForm.controls.category.disable();
    this.policyForm.controls.facilityId.disable();
  }

  protected cancelEditPolicy(): void {
    this.editingPolicyId.set(null);
    this.policyForm.controls.category.enable();
    this.policyForm.controls.facilityId.enable();
    this.policyForm.reset({ category: 1, facilityId: null, retentionYears: 7, effectiveFrom: '' });
  }

  protected toggleShowInactivePolicies(): void {
    this.showInactivePolicies.update((value) => !value);
    this.loadPolicies();
  }

  protected togglePolicyActive(policy: RecordRetentionPolicy): void {
    const nextActive = !policy.isActive;

    this.policyService.setActive(policy.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'recordRetention.policies.toast.activated' : 'recordRetention.policies.toast.deactivated'));
        this.loadPolicies();
      },
      error: () => this.toastService.error(this.translate.instant('recordRetention.policies.toast.updateStatusFailed')),
    });
  }

  protected savePolicy(): void {
    if (this.policyForm.invalid) {
      return;
    }

    const value = this.policyForm.getRawValue();
    const editingId = this.editingPolicyId();
    this.savingPolicy.set(true);

    const request$: Observable<unknown> = editingId
      ? this.policyService.revise({ previousPolicyId: editingId, effectiveFrom: value.effectiveFrom, retentionYears: value.retentionYears }, crypto.randomUUID())
      : this.policyService.create(
          { category: value.category, facilityId: value.facilityId, effectiveFrom: value.effectiveFrom, retentionYears: value.retentionYears },
          crypto.randomUUID(),
        );

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(editingId ? 'recordRetention.policies.toast.revised' : 'recordRetention.policies.toast.created'));
        this.savingPolicy.set(false);
        this.cancelEditPolicy();
        this.loadPolicies();
      },
      error: () => {
        this.toastService.error(this.translate.instant('recordRetention.policies.toast.saveFailed'));
        this.savingPolicy.set(false);
      },
    });
  }

  private loadPolicies(): void {
    this.policyService.list(null, null, this.showInactivePolicies()).subscribe((policies) => this.policies.set([...policies]));
  }

  protected toggleShowLiftedHolds(): void {
    this.showLiftedHolds.update((value) => !value);
    this.loadHolds();
  }

  protected placeHold(): void {
    if (this.holdForm.invalid) {
      return;
    }

    const value = this.holdForm.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.placingHold.set(true);

    this.legalHoldService.place({ employeeId: value.employeeId, reason: value.reason, caseReference: value.caseReference || null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('recordRetention.legalHolds.toast.placed'));
        this.placingHold.set(false);
        this.holdForm.reset({ employeeId: null, reason: '', caseReference: '' });
        this.loadHolds();
      },
      error: () => {
        this.toastService.error(this.translate.instant('recordRetention.legalHolds.toast.placeFailed'));
        this.placingHold.set(false);
      },
    });
  }

  protected liftHold(hold: LegalHold): void {
    this.legalHoldService.lift(hold.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('recordRetention.legalHolds.toast.lifted'));
        this.loadHolds();
      },
      error: () => this.toastService.error(this.translate.instant('recordRetention.legalHolds.toast.liftFailed')),
    });
  }

  private loadHolds(): void {
    this.legalHoldService.list(null, this.showLiftedHolds()).subscribe((holds) => this.holds.set([...holds]));
  }

  private loadComplianceRecords(): void {
    this.policyService.listEmployeeFilesPastRetention().subscribe((records) => this.complianceRecords.set([...records]));
  }

  protected dateOnly(value: string): string {
    return value.slice(0, 10);
  }
}
