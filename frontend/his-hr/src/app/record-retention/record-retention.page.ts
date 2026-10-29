import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, TableModule, HrNavComponent, TranslatePipe],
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

              <form (ngSubmit)="savePolicy()" class="master-data-page__form">
                <pf-dynamic-form [definition]="policyFormDefinition()" [form]="policyForm" />

                <div class="master-data-page__form-actions">
                  @if (editingPolicyId()) {
                    <gl-button type="button" variant="secondary" (pressed)="cancelEditPolicy()">{{ 'common.cancel' | translate }}</gl-button>
                  }
                  <gl-button [loading]="savingPolicy()" [disabled]="!policyFormState.valid()" (pressed)="savePolicy()">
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

              <form (ngSubmit)="placeHold()" class="master-data-page__form">
                <pf-dynamic-form [definition]="holdFormDefinition()" [form]="holdForm" />

                <div class="master-data-page__form-actions">
                  <gl-button [loading]="placingHold()" [disabled]="!holdFormState.valid()" (pressed)="placeHold()">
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
  protected readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<RecordRetentionTab>('policies');

  protected readonly facilities = signal<Facility[]>([]);
  protected readonly facilityFieldOptions = computed<readonly FieldOption[]>(() => this.facilities().map((f) => ({ id: f.id, label: f.name })));
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeOptions = computed(() => this.employees().map((x) => ({ label: `${x.employeeNumber} — ${x.fullName}`, value: x.id })));
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((x) => ({ id: x.id, label: `${x.employeeNumber} — ${x.fullName}` })));

  protected readonly categoryOptions = computed(() => {
    this.translate.currentLang();
    return RECORD_RETENTION_CATEGORIES.map((c) => ({ value: c.value, label: this.translate.instant(`recordRetention.categories.${c.name}`) }));
  });
  protected readonly categoryFieldOptions = computed<readonly FieldOption[]>(() => this.categoryOptions().map((c) => ({ id: String(c.value), label: c.label })));

  protected readonly policies = signal<RecordRetentionPolicy[]>([]);
  protected readonly showInactivePolicies = signal(false);
  protected readonly savingPolicy = signal(false);
  protected readonly editingPolicyId = signal<string | null>(null);

  private static readonly POLICY_FIELDS: readonly FieldDefinition[] = [
    { key: 'category', fieldType: 'select', required: true },
    { key: 'facilityId', fieldType: 'select' },
    { key: 'retentionYears', fieldType: 'number', required: true, validators: [Validators.min(1)] },
    { key: 'effectiveFrom', fieldType: 'date', required: true },
  ];

  protected readonly policyForm = buildFormGroup({ id: 'record-retention-policy', fields: RecordRetentionPage.POLICY_FIELDS }, { category: '1', retentionYears: 7 });
  protected readonly policyFormState = trackFormInstanceState(this.policyForm);

  protected readonly policyFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'record-retention-policy',
      fields: [
        { ...RecordRetentionPage.POLICY_FIELDS[0], label: this.translate.instant('recordRetention.policies.category'), props: { options: this.categoryFieldOptions() } },
        { ...RecordRetentionPage.POLICY_FIELDS[1], label: this.translate.instant('common.facility'), props: { options: this.facilityFieldOptions(), showClear: true, placeholder: this.translate.instant('recordRetention.policies.allFacilitiesGlobal') } },
        { ...RecordRetentionPage.POLICY_FIELDS[2], label: this.translate.instant('recordRetention.policies.retentionYears') },
        { ...RecordRetentionPage.POLICY_FIELDS[3], label: this.translate.instant('recordRetention.policies.effectiveFrom') },
      ],
    };
  });

  protected readonly holds = signal<LegalHold[]>([]);
  protected readonly showLiftedHolds = signal(false);
  protected readonly placingHold = signal(false);

  private static readonly HOLD_FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'reason', fieldType: 'textarea', required: true },
    { key: 'caseReference', fieldType: 'text' },
  ];

  protected readonly holdForm = buildFormGroup({ id: 'legal-hold', fields: RecordRetentionPage.HOLD_FIELDS });
  protected readonly holdFormState = trackFormInstanceState(this.holdForm);

  protected readonly holdFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'legal-hold',
      fields: [
        { ...RecordRetentionPage.HOLD_FIELDS[0], label: this.translate.instant('recordRetention.legalHolds.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('recordRetention.legalHolds.selectEmployee') } },
        { ...RecordRetentionPage.HOLD_FIELDS[1], label: this.translate.instant('recordRetention.legalHolds.reason') },
        { ...RecordRetentionPage.HOLD_FIELDS[2], label: this.translate.instant('recordRetention.legalHolds.caseReference') },
      ],
    };
  });

  protected readonly complianceRecords = signal<RetentionComplianceRecord[]>([]);

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.facilityService.list(null, null, false, 1, 200).subscribe((page) => this.facilities.set([...page.items]));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadPolicies();
    this.loadHolds();
    this.loadComplianceRecords();
  }

  protected editPolicy(policy: RecordRetentionPolicy): void {
    this.editingPolicyId.set(policy.id);
    this.policyForm.patchValue({
      category: String(RECORD_RETENTION_CATEGORIES.find((c) => c.name === policy.category)?.value ?? 1),
      facilityId: policy.facilityId,
      retentionYears: policy.retentionYears,
      effectiveFrom: '',
    });
    this.policyForm.controls['category'].disable();
    this.policyForm.controls['facilityId'].disable();
  }

  protected cancelEditPolicy(): void {
    this.editingPolicyId.set(null);
    this.policyForm.controls['category'].enable();
    this.policyForm.controls['facilityId'].enable();
    this.policyForm.reset({ category: '1', facilityId: null, retentionYears: 7, effectiveFrom: '' });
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
          { category: Number(value.category), facilityId: value.facilityId, effectiveFrom: value.effectiveFrom, retentionYears: value.retentionYears },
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
