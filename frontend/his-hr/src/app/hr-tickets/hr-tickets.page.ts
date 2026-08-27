import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { HrTicket, TICKET_CATEGORIES, TICKET_PRIORITIES, TICKET_STATUSES } from './hr-tickets.models';
import { HrTicketsService } from './hr-tickets.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-hr-tickets-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>HR Service Desk</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Log Ticket on Behalf of Employee</h2>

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
                Category
                <select class="master-data-page__select" formControlName="category">
                  @for (c of categories; track c.value) {
                    <option [ngValue]="c.value">{{ c.label }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                Priority
                <select class="master-data-page__select" formControlName="priority">
                  @for (p of priorities; track p.value) {
                    <option [ngValue]="p.value">{{ p.label }}</option>
                  }
                </select>
              </label>

              <gl-input label="Subject" formControlName="subject" [required]="true" />
              <gl-input label="Description" formControlName="description" [required]="true" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Log Ticket</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">Tickets</h2>
            </div>

            <div class="master-data-page__row" style="display:flex; gap: var(--gl-space-4); flex-wrap: wrap;">
              <label class="master-data-page__field">
                Category
                <select class="master-data-page__select" [ngModel]="filterCategory()" (ngModelChange)="onFilterCategoryChange($event)">
                  <option [ngValue]="null">All categories</option>
                  @for (c of categories; track c.value) {
                    <option [ngValue]="c.value">{{ c.label }}</option>
                  }
                </select>
              </label>
              <label class="master-data-page__field">
                Status
                <select class="master-data-page__select" [ngModel]="filterStatus()" (ngModelChange)="onFilterStatusChange($event)">
                  <option [ngValue]="null">All statuses</option>
                  @for (s of statusOptions; track s.value) {
                    <option [ngValue]="s.value">{{ s.label }}</option>
                  }
                </select>
              </label>
              <label class="master-data-page__field">
                Assigned Agent
                <select class="master-data-page__select" [ngModel]="filterAgentId()" (ngModelChange)="onFilterAgentChange($event)">
                  <option [ngValue]="null">All agents</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>
            </div>

            @if (loading()) {
              <p class="master-data-page__empty">Loading...</p>
            } @else if (tickets().length === 0) {
              <p class="master-data-page__empty">No tickets found.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Number</th>
                      <th>Employee</th>
                      <th>Category</th>
                      <th>Priority</th>
                      <th>Subject</th>
                      <th>Due By</th>
                      <th>Agent</th>
                      <th>Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (t of tickets(); track t.id) {
                      <tr (click)="open(t)" class="master-data-page__row">
                        <td class="master-data-page__code">{{ t.ticketNumber }}</td>
                        <td>{{ t.employeeNumber }} — {{ t.employeeName }}</td>
                        <td>{{ t.category }}</td>
                        <td>{{ t.priority }}</td>
                        <td>{{ t.subject }}</td>
                        <td>{{ t.dueBy }}</td>
                        <td>{{ t.assignedAgentName ?? '—' }}</td>
                        <td>{{ t.status }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }

            @if (totalCount() > 0) {
              <div class="we-list__pager" style="display:flex; align-items:center; gap: var(--gl-space-3);">
                <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
                <span>Page {{ pageNumber() }} of {{ totalPages() }}</span>
                <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class HrTicketsPage {
  private readonly ticketsService = inject(HrTicketsService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly categories = TICKET_CATEGORIES;
  protected readonly priorities = TICKET_PRIORITIES;
  protected readonly statusOptions = TICKET_STATUSES.map((label, index) => ({ value: index + 1, label }));

  protected readonly employees = signal<Employee[]>([]);
  protected readonly tickets = signal<HrTicket[]>([]);
  protected readonly creating = signal(false);
  protected readonly loading = signal(false);

  protected readonly filterCategory = signal<number | null>(null);
  protected readonly filterStatus = signal<number | null>(null);
  protected readonly filterAgentId = signal<string | null>(null);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    category: [1],
    priority: [2],
    subject: ['', Validators.required],
    description: ['', Validators.required],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.load();
  }

  protected onFilterCategoryChange(value: number | null): void {
    this.filterCategory.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onFilterStatusChange(value: number | null): void {
    this.filterStatus.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onFilterAgentChange(value: string | null): void {
    this.filterAgentId.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((p) => p - 1);
      this.load();
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((p) => p + 1);
      this.load();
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

    this.ticketsService
      .create(
        { employeeId: value.employeeId, category: value.category, priority: value.priority, subject: value.subject, description: value.description },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (response) => {
          this.toastService.success('Ticket logged.');
          this.creating.set(false);
          this.form.reset({ category: 1, priority: 2 });
          this.router.navigate(['/hr-tickets', response.id]);
        },
        error: () => {
          this.toastService.error('Failed to log ticket.');
          this.creating.set(false);
        },
      });
  }

  protected open(ticket: HrTicket): void {
    this.router.navigate(['/hr-tickets', ticket.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.ticketsService
      .list(null, this.filterAgentId(), this.filterCategory(), this.filterStatus(), this.pageNumber(), PAGE_SIZE)
      .subscribe({
        next: (page) => {
          this.tickets.set([...page.items]);
          this.totalCount.set(page.totalCount);
          this.totalPages.set(Math.max(page.totalPages, 1));
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error('Failed to load tickets.');
          this.loading.set(false);
        },
      });
  }
}
