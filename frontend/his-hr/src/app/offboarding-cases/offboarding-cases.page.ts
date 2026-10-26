import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { OFFBOARDING_CASE_STATUSES, OffboardingCase, TERMINATION_REASONS } from './offboarding-cases.models';
import { OffboardingCaseService } from './offboarding-cases.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-offboarding-cases-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'offboardingCases.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'offboardingCases.list.newCaseTitle' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">
                  {{ 'offboardingCases.list.createCase' | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'offboardingCases.list.casesTitle' | translate }}</h2>

            <div class="master-data-page__form" style="flex-direction: row; flex-wrap: wrap; gap: var(--gl-space-4);">
              <label class="master-data-page__field">
                {{ 'common.status' | translate }}
                <select class="master-data-page__select" [ngModel]="statusFilter()" (ngModelChange)="onStatusFilterChange($event)">
                  <option [ngValue]="null">{{ 'offboardingCases.list.allStatuses' | translate }}</option>
                  @for (s of statuses; track s.value) {
                    <option [ngValue]="s.value">{{ ('offboardingCases.statuses.' + s.translationKey) | translate }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                {{ 'offboardingCases.list.terminationReasonLabel' | translate }}
                <select class="master-data-page__select" [ngModel]="reasonFilter()" (ngModelChange)="onReasonFilterChange($event)">
                  <option [ngValue]="null">{{ 'offboardingCases.list.allReasons' | translate }}</option>
                  @for (r of terminationReasons; track r.value) {
                    <option [ngValue]="r.value">{{ ('offboardingCases.reasons.' + r.translationKey) | translate }}</option>
                  }
                </select>
              </label>
            </div>

            @if (loading()) {
              <p class="master-data-page__empty">{{ 'offboardingCases.list.loading' | translate }}</p>
            } @else if (filteredCases().length === 0) {
              <p class="master-data-page__empty">{{ 'offboardingCases.list.noResults' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'offboardingCases.list.employee' | translate }}</th>
                      <th>{{ 'offboardingCases.list.reason' | translate }}</th>
                      <th>{{ 'offboardingCases.list.lastWorkingDate' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (c of filteredCases(); track c.id) {
                      <tr (click)="open(c)" class="master-data-page__row">
                        <td>{{ c.employeeName }}</td>
                        <td>{{ ('offboardingCases.reasons.' + reasonTranslationKey(c.terminationReason)) | translate }}</td>
                        <td>{{ c.lastWorkingDate }}</td>
                        <td>{{ ('offboardingCases.statuses.' + statusTranslationKey(c.status)) | translate }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>

              @if (totalCount() > 0) {
                <div class="master-data-page__form-actions" style="justify-content: space-between; align-items: center;">
                  <span class="master-data-page__empty">{{
                    translate.instant('offboardingCases.list.pageOfTotal', { page: pageNumber(), total: totalPages(), count: totalCount() })
                  }}</span>
                  <div style="display: flex; gap: var(--gl-space-2);">
                    <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{
                      'common.previous' | translate
                    }}</gl-button>
                    <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{
                      'common.next' | translate
                    }}</gl-button>
                  </div>
                </div>
              }
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class OffboardingCasesPage {
  private readonly caseService = inject(OffboardingCaseService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly terminationReasons = TERMINATION_REASONS;
  protected readonly statuses = OFFBOARDING_CASE_STATUSES;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: `${e.employeeNumber} — ${e.fullName}` })));
  protected readonly terminationReasonFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.terminationReasons.map((r) => ({ id: String(r.value), label: this.translate.instant(`offboardingCases.reasons.${r.translationKey}`) }));
  });
  protected readonly cases = signal<OffboardingCase[]>([]);
  protected readonly creating = signal(false);
  protected readonly loading = signal(false);

  protected readonly statusFilter = signal<number | null>(null);
  protected readonly reasonFilter = signal<number | null>(null);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'terminationReason', fieldType: 'select' },
    { key: 'noticeDate', fieldType: 'date', required: true },
    { key: 'lastWorkingDate', fieldType: 'date', required: true },
    { key: 'initiatedBy', fieldType: 'text', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'offboarding-case', fields: OffboardingCasesPage.FIELDS }, { terminationReason: '1' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'offboarding-case',
      fields: [
        { ...OffboardingCasesPage.FIELDS[0], label: this.translate.instant('offboardingCases.list.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('offboardingCases.list.selectEmployeePlaceholder') } },
        { ...OffboardingCasesPage.FIELDS[1], label: this.translate.instant('offboardingCases.list.terminationReasonLabel'), props: { options: this.terminationReasonFieldOptions() } },
        { ...OffboardingCasesPage.FIELDS[2], label: this.translate.instant('offboardingCases.list.noticeDate') },
        { ...OffboardingCasesPage.FIELDS[3], label: this.translate.instant('offboardingCases.list.lastWorkingDate') },
        { ...OffboardingCasesPage.FIELDS[4], label: this.translate.instant('offboardingCases.list.initiatedBy') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadCases();
  }

  protected reasonTranslationKey(name: string): string {
    return TERMINATION_REASONS.find((r) => r.name === name)?.translationKey ?? name;
  }

  protected statusTranslationKey(name: string): string {
    return OFFBOARDING_CASE_STATUSES.find((s) => s.name === name)?.translationKey ?? name;
  }

  /** Client-side, since the reason filter has no server-side query parameter (only employeeId/status do). */
  protected filteredCases(): OffboardingCase[] {
    const reason = this.reasonFilter();

    if (reason === null) {
      return this.cases();
    }

    const reasonName = this.terminationReasons.find((r) => r.value === reason)?.name;
    return this.cases().filter((c) => c.terminationReason === reasonName);
  }

  protected onStatusFilterChange(value: number | null): void {
    this.statusFilter.set(value);
    this.pageNumber.set(1);
    this.loadCases();
  }

  protected onReasonFilterChange(value: number | null): void {
    this.reasonFilter.set(value);
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);
      this.loadCases();
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);
      this.loadCases();
    }
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.creating.set(true);

    this.caseService
      .create(
        {
          employeeId: value.employeeId,
          terminationReason: Number(value.terminationReason),
          noticeDate: value.noticeDate,
          lastWorkingDate: value.lastWorkingDate,
          initiatedBy: value.initiatedBy,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success(this.translate.instant('offboardingCases.toast.created'));
          this.creating.set(false);
          this.router.navigate(['/offboarding-cases', id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('offboardingCases.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(offboardingCase: OffboardingCase): void {
    this.router.navigate(['/offboarding-cases', offboardingCase.id]);
  }

  private loadCases(): void {
    this.loading.set(true);

    this.caseService.list(null, this.statusFilter(), this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.cases.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('offboardingCases.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
