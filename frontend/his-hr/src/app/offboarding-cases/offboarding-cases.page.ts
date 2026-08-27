import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { OFFBOARDING_CASE_STATUSES, OffboardingCase, TERMINATION_REASONS } from './offboarding-cases.models';
import { OffboardingCaseService } from './offboarding-cases.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-offboarding-cases-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Offboarding Cases</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">New Case</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field">
                Employee <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="employeeId">
                  <option [ngValue]="null">Select employee...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                Termination Reason
                <select class="master-data-page__select" formControlName="terminationReason">
                  @for (r of terminationReasons; track r.value) {
                    <option [ngValue]="r.value">{{ r.label }}</option>
                  }
                </select>
              </label>

              <gl-input type="date" label="Notice Date" formControlName="noticeDate" [required]="true" placeholder="YYYY-MM-DD" />
              <gl-input type="date" label="Last Working Date" formControlName="lastWorkingDate" [required]="true" placeholder="YYYY-MM-DD" />
              <gl-input label="Initiated By" formControlName="initiatedBy" [required]="true" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Case</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Cases</h2>

            <div class="master-data-page__form" style="flex-direction: row; flex-wrap: wrap; gap: var(--gl-space-4);">
              <label class="master-data-page__field">
                Status
                <select class="master-data-page__select" [ngModel]="statusFilter()" (ngModelChange)="onStatusFilterChange($event)">
                  <option [ngValue]="null">All statuses</option>
                  @for (s of statuses; track s.value) {
                    <option [ngValue]="s.value">{{ s.label }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                Termination Reason
                <select class="master-data-page__select" [ngModel]="reasonFilter()" (ngModelChange)="onReasonFilterChange($event)">
                  <option [ngValue]="null">All reasons</option>
                  @for (r of terminationReasons; track r.value) {
                    <option [ngValue]="r.value">{{ r.label }}</option>
                  }
                </select>
              </label>
            </div>

            @if (loading()) {
              <p class="master-data-page__empty">Loading...</p>
            } @else if (filteredCases().length === 0) {
              <p class="master-data-page__empty">No offboarding cases found.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Reason</th>
                      <th>Last Working Date</th>
                      <th>Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (c of filteredCases(); track c.id) {
                      <tr (click)="open(c)" class="master-data-page__row">
                        <td>{{ c.employeeName }}</td>
                        <td>{{ c.terminationReason }}</td>
                        <td>{{ c.lastWorkingDate }}</td>
                        <td>{{ c.status }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>

              @if (totalCount() > 0) {
                <div class="master-data-page__form-actions" style="justify-content: space-between; align-items: center;">
                  <span class="master-data-page__empty">Page {{ pageNumber() }} of {{ totalPages() }} ({{ totalCount() }} total)</span>
                  <div style="display: flex; gap: var(--gl-space-2);">
                    <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
                    <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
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
  private readonly formBuilder = inject(FormBuilder);

  protected readonly terminationReasons = TERMINATION_REASONS;
  protected readonly statuses = OFFBOARDING_CASE_STATUSES;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly cases = signal<OffboardingCase[]>([]);
  protected readonly creating = signal(false);
  protected readonly loading = signal(false);

  protected readonly statusFilter = signal<number | null>(null);
  protected readonly reasonFilter = signal<number | null>(null);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    terminationReason: [1],
    noticeDate: ['', Validators.required],
    lastWorkingDate: ['', Validators.required],
    initiatedBy: ['', Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.loadCases();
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
          terminationReason: value.terminationReason,
          noticeDate: value.noticeDate,
          lastWorkingDate: value.lastWorkingDate,
          initiatedBy: value.initiatedBy,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (id) => {
          this.toastService.success('Offboarding case created.');
          this.creating.set(false);
          this.router.navigate(['/offboarding-cases', id]);
        },
        error: () => {
          this.toastService.error('Failed to create offboarding case.');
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
        this.toastService.error('Failed to load offboarding cases.');
        this.loading.set(false);
      },
    });
  }
}
