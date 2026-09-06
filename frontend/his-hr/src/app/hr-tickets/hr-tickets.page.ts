import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import {
  HrTicket,
  TICKET_CATEGORIES,
  TICKET_PRIORITIES,
  TICKET_STATUSES,
  ticketCategoryTranslationKey,
  ticketPriorityTranslationKey,
  ticketStatusTranslationKey,
} from './hr-tickets.models';
import { HrTicketsService } from './hr-tickets.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-hr-tickets-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'hrTickets.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'hrTickets.list.logTicketTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <label class="master-data-page__field">
                {{ 'hrTickets.list.employee' | translate }} <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="employeeId">
                  <option [ngValue]="null">{{ 'hrTickets.list.selectEmployee' | translate }}</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                {{ 'hrTickets.list.category' | translate }}
                <select class="master-data-page__select" formControlName="category">
                  @for (c of categoryOptions(); track c.value) {
                    <option [ngValue]="c.value">{{ c.label }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                {{ 'hrTickets.list.priority' | translate }}
                <select class="master-data-page__select" formControlName="priority">
                  @for (p of priorityOptions(); track p.value) {
                    <option [ngValue]="p.value">{{ p.label }}</option>
                  }
                </select>
              </label>

              <gl-input [label]="'hrTickets.list.subject' | translate" formControlName="subject" [required]="true" />
              <gl-input [label]="'hrTickets.list.description' | translate" formControlName="description" [required]="true" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'hrTickets.list.logTicket' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'hrTickets.list.ticketsTitle' | translate }}</h2>
            </div>

            <div class="master-data-page__row" style="display:flex; gap: var(--gl-space-4); flex-wrap: wrap;">
              <label class="master-data-page__field">
                {{ 'hrTickets.list.category' | translate }}
                <select class="master-data-page__select" [ngModel]="filterCategory()" (ngModelChange)="onFilterCategoryChange($event)">
                  <option [ngValue]="null">{{ 'hrTickets.list.allCategories' | translate }}</option>
                  @for (c of categoryOptions(); track c.value) {
                    <option [ngValue]="c.value">{{ c.label }}</option>
                  }
                </select>
              </label>
              <label class="master-data-page__field">
                {{ 'common.status' | translate }}
                <select class="master-data-page__select" [ngModel]="filterStatus()" (ngModelChange)="onFilterStatusChange($event)">
                  <option [ngValue]="null">{{ 'hrTickets.list.allStatuses' | translate }}</option>
                  @for (s of statusOptions(); track s.value) {
                    <option [ngValue]="s.value">{{ s.label }}</option>
                  }
                </select>
              </label>
              <label class="master-data-page__field">
                {{ 'hrTickets.list.assignedAgent' | translate }}
                <select class="master-data-page__select" [ngModel]="filterAgentId()" (ngModelChange)="onFilterAgentChange($event)">
                  <option [ngValue]="null">{{ 'hrTickets.list.allAgents' | translate }}</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.fullName }}</option>
                  }
                </select>
              </label>
            </div>

            @if (loading()) {
              <p class="master-data-page__empty">{{ 'hrTickets.list.loading' | translate }}</p>
            } @else if (tickets().length === 0) {
              <p class="master-data-page__empty">{{ 'hrTickets.list.noResults' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'hrTickets.list.columnNumber' | translate }}</th>
                      <th>{{ 'hrTickets.list.columnEmployee' | translate }}</th>
                      <th>{{ 'hrTickets.list.columnCategory' | translate }}</th>
                      <th>{{ 'hrTickets.list.columnPriority' | translate }}</th>
                      <th>{{ 'hrTickets.list.columnSubject' | translate }}</th>
                      <th>{{ 'hrTickets.list.columnDueBy' | translate }}</th>
                      <th>{{ 'hrTickets.list.columnAgent' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (t of tickets(); track t.id) {
                      <tr (click)="open(t)" class="master-data-page__row">
                        <td class="master-data-page__code">{{ t.ticketNumber }}</td>
                        <td>{{ t.employeeNumber }} — {{ t.employeeName }}</td>
                        <td>{{ categoryLabel(t.category) }}</td>
                        <td>{{ priorityLabel(t.priority) }}</td>
                        <td>{{ t.subject }}</td>
                        <td>{{ t.dueBy }}</td>
                        <td>{{ t.assignedAgentName ?? '—' }}</td>
                        <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(t.status)">{{ statusLabel(t.status) }}</span></td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }

            @if (totalCount() > 0) {
              <div class="we-list__pager" style="display:flex; align-items:center; gap: var(--gl-space-3);">
                <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
                <span>{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
                <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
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
  protected readonly translate = inject(TranslateService);

  protected readonly categoryOptions = computed(() => {
    this.translate.currentLang();
    return TICKET_CATEGORIES.map((c) => ({ value: c.value, label: this.translate.instant(`hrTickets.categories.${c.translationKey}`) }));
  });
  protected readonly priorityOptions = computed(() => {
    this.translate.currentLang();
    return TICKET_PRIORITIES.map((p) => ({ value: p.value, label: this.translate.instant(`hrTickets.priorities.${p.translationKey}`) }));
  });
  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return TICKET_STATUSES.map((s) => ({ value: s.value, label: this.translate.instant(`hrTickets.statuses.${s.translationKey}`) }));
  });

  protected readonly badgeTone = statusBadgeTone;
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

  protected categoryLabel(name: string): string {
    return this.translate.instant(`hrTickets.categories.${ticketCategoryTranslationKey(name)}`);
  }

  protected priorityLabel(name: string): string {
    return this.translate.instant(`hrTickets.priorities.${ticketPriorityTranslationKey(name)}`);
  }

  protected statusLabel(name: string): string {
    return this.translate.instant(`hrTickets.statuses.${ticketStatusTranslationKey(name)}`);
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
          this.toastService.success(this.translate.instant('hrTickets.toast.logged'));
          this.creating.set(false);
          this.form.reset({ category: 1, priority: 2 });
          this.router.navigate(['/hr-tickets', response.id]);
        },
        error: () => {
          this.toastService.error(this.translate.instant('hrTickets.toast.logFailed'));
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
          this.toastService.error(this.translate.instant('hrTickets.toast.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
