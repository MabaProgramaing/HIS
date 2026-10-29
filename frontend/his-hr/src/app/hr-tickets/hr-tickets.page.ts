import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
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
  imports: [AppShellLayoutComponent, ButtonComponent, DynamicFormComponent, FormsModule, HrNavComponent, TranslatePipe],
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

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'hrTickets.list.logTicket' | translate }}</gl-button>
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

  protected readonly categoryFieldOptions = computed<readonly FieldOption[]>(() => this.categoryOptions().map((c) => ({ id: String(c.value), label: c.label })));
  protected readonly priorityFieldOptions = computed<readonly FieldOption[]>(() => this.priorityOptions().map((p) => ({ id: String(p.value), label: p.label })));
  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly employeeFieldOptions = computed<readonly FieldOption[]>(() => this.employees().map((e) => ({ id: e.id, label: `${e.employeeNumber} — ${e.fullName}` })));
  protected readonly tickets = signal<HrTicket[]>([]);
  protected readonly creating = signal(false);
  protected readonly loading = signal(false);

  protected readonly filterCategory = signal<number | null>(null);
  protected readonly filterStatus = signal<number | null>(null);
  protected readonly filterAgentId = signal<string | null>(null);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'employeeId', fieldType: 'select', required: true },
    { key: 'category', fieldType: 'select' },
    { key: 'priority', fieldType: 'select' },
    { key: 'subject', fieldType: 'text', required: true },
    { key: 'description', fieldType: 'textarea', required: true },
  ];

  protected readonly form = buildFormGroup({ id: 'hr-ticket', fields: HrTicketsPage.FIELDS }, { category: '1', priority: '2' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'hr-ticket',
      fields: [
        { ...HrTicketsPage.FIELDS[0], label: this.translate.instant('hrTickets.list.employee'), props: { options: this.employeeFieldOptions(), filter: true, placeholder: this.translate.instant('hrTickets.list.selectEmployee') } },
        { ...HrTicketsPage.FIELDS[1], label: this.translate.instant('hrTickets.list.category'), props: { options: this.categoryFieldOptions() } },
        { ...HrTicketsPage.FIELDS[2], label: this.translate.instant('hrTickets.list.priority'), props: { options: this.priorityFieldOptions() } },
        { ...HrTicketsPage.FIELDS[3], label: this.translate.instant('hrTickets.list.subject') },
        { ...HrTicketsPage.FIELDS[4], label: this.translate.instant('hrTickets.list.description') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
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
        { employeeId: value.employeeId, category: Number(value.category), priority: Number(value.priority), subject: value.subject, description: value.description },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (response) => {
          this.toastService.success(this.translate.instant('hrTickets.toast.logged'));
          this.creating.set(false);
          this.form.reset({ category: '1', priority: '2' });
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
