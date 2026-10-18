import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { FiscalPeriod, FiscalYear } from './fiscal-year.models';
import { FiscalYearService } from './fiscal-year.service';

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-billing-fiscal-year-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DialogModule,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="fiscal-page">
        <header class="fiscal-page__header">
          <div>
            <h1>Fiscal Years & Periods</h1>
            <p class="fiscal-page__subtitle">The accounting calendar a Journal Entry must post into. Closing/locking blocks new postings.</p>
          </div>
          <p-button label="New Fiscal Year" icon="pi pi-plus" (onClick)="saveYearDialogOpen.set(true)" />
        </header>

        <div class="fiscal-page__grid">
          <p-dialog header="New Fiscal Year" [modal]="true" [(visible)]="saveYearDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="yearForm" (ngSubmit)="saveYear()" class="fiscal-page__form">
              <label class="fiscal-page__field">
                Code <span class="fiscal-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="FY2026" />
              </label>
              <label class="fiscal-page__field">
                Name <span class="fiscal-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" placeholder="Fiscal Year 2026" />
              </label>
              <label class="fiscal-page__field">
                Start Date <span class="fiscal-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="startDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="fiscal-page__field">
                End Date <span class="fiscal-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="endDate" placeholder="YYYY-MM-DD" />
              </label>
              <div class="fiscal-page__form-actions">
                <p-button type="submit" [loading]="creatingYear()" [disabled]="yearForm.invalid" label="Add Fiscal Year" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="fiscal-page__card-header">
                <span class="fiscal-page__card-title">Fiscal Years</span>
              </div>
            </ng-template>

            <label class="fiscal-page__field">
              Retained Earnings Account (used when closing a fiscal year)
              <p-select [options]="postingAccounts()" optionLabel="code" optionValue="id" placeholder="Select account..." [ngModel]="retainedEarningsAccountId()" (ngModelChange)="retainedEarningsAccountId.set($event)" [ngModelOptions]="{ standalone: true }">
                <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
              </p-select>
            </label>

            @if (fiscalYears().length === 0) {
              <div class="fiscal-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-calendar" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No fiscal years yet</p>
                <p class="billing-empty__subtitle">Add one using the button above.</p>
              </div>
            } @else {
              <p-table [value]="fiscalYears()" selectionMode="single" [selection]="selectedYear()" dataKey="id" styleClass="billing-table" (onRowSelect)="onYearRowSelect($event.data)">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Start</th>
                    <th>End</th>
                    <th>Status</th>
                    <th class="fiscal-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-year>
                  <tr [pSelectableRow]="year">
                    <td class="fiscal-page__code">{{ year.code }}</td>
                    <td>{{ year.name }}</td>
                    <td>{{ year.startDate }}</td>
                    <td>{{ year.endDate }}</td>
                    <td><p-tag [severity]="yearSeverity(year.status)" [value]="year.status" /></td>
                    <td class="fiscal-page__actions-col">
                      @if (year.status === 'Open') {
                        <p-button severity="secondary" [text]="true" label="Close" (onClick)="closeYear(year)" />
                      }
                      @if (year.status === 'Closed') {
                        <p-button severity="secondary" [text]="true" label="Reopen" (onClick)="reopenYear(year)" />
                        <p-button severity="secondary" [text]="true" label="Lock" (onClick)="lockYear(year)" />
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        </div>

        @if (selectedYear(); as year) {
          <div class="fiscal-page__grid">
            <div class="billing-actions-row">
              <p-button label="New Fiscal Period" icon="pi pi-plus" (onClick)="savePeriodDialogOpen.set(true)" />
            </div>
            <p-dialog header="New Fiscal Period" [modal]="true" [(visible)]="savePeriodDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="fiscal-page__hint">Periods within {{ year.name }}.</p>
              <form [formGroup]="periodForm" (ngSubmit)="savePeriod(year.id)" class="fiscal-page__form">
                <label class="fiscal-page__field">
                  Name <span class="fiscal-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="name" placeholder="January 2026" />
                </label>
                <label class="fiscal-page__field">
                  Start Date <span class="fiscal-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="startDate" placeholder="YYYY-MM-DD" />
                </label>
                <label class="fiscal-page__field">
                  End Date <span class="fiscal-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="endDate" placeholder="YYYY-MM-DD" />
                </label>
                <div class="fiscal-page__form-actions">
                  <p-button type="submit" [loading]="creatingPeriod()" [disabled]="periodForm.invalid" label="Add Period" />
                </div>
              </form>
            </p-dialog>

            <p-card>
              <ng-template #header>
                <div class="fiscal-page__card-header">
                  <span class="fiscal-page__card-title">Periods in {{ year.name }}</span>
                </div>
              </ng-template>

              @if (periods().length === 0) {
                <div class="fiscal-page__empty">
                  <span class="billing-empty__icon"><i class="pi pi-calendar-clock" aria-hidden="true"></i></span>
                  <p class="billing-empty__title">No periods yet</p>
                  <p class="billing-empty__subtitle">Add one using the button above -- typically one per month.</p>
                </div>
              } @else {
                <ul class="fiscal-page__list">
                  @for (period of periods(); track period.id) {
                    <li class="fiscal-page__list-row">
                      <span class="fiscal-page__period-name">
                        <span>{{ period.name }}</span>
                        <span class="fiscal-page__dates">{{ period.startDate }} -- {{ period.endDate }}</span>
                        <p-tag [severity]="periodSeverity(period.status)" [value]="period.status" />
                      </span>
                      <span>
                        @if (period.status === 'Open') {
                          <p-button severity="secondary" [text]="true" label="Soft Close" (onClick)="softClosePeriod(year.id, period)" />
                          <p-button severity="secondary" [text]="true" label="Close" (onClick)="closePeriod(year.id, period)" />
                        }
                        @if (period.status === 'SoftClosed') {
                          <p-button severity="secondary" [text]="true" label="Close" (onClick)="closePeriod(year.id, period)" />
                        }
                        @if (period.status === 'Closed') {
                          <p-button severity="secondary" [text]="true" label="Reopen" (onClick)="reopenPeriod(year.id, period)" />
                          <p-button severity="secondary" [text]="true" label="Lock" (onClick)="lockPeriod(year.id, period)" />
                        }
                      </span>
                    </li>
                  }
                </ul>
              }
            </p-card>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './fiscal-year-list.page.scss',
})
export class FiscalYearListPage {
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly accountService = inject(AccountService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly saveYearDialogOpen = signal(false);
  protected readonly savePeriodDialogOpen = signal(false);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly periods = signal<FiscalPeriod[]>([]);
  protected readonly selectedYear = signal<FiscalYear | null>(null);
  protected readonly creatingYear = signal(false);
  protected readonly creatingPeriod = signal(false);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));
  protected readonly retainedEarningsAccountId = signal<string | null>(null);

  protected readonly yearForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    startDate: ['', [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    endDate: ['', [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
  });

  protected readonly periodForm = this.formBuilder.nonNullable.group({
    name: ['', Validators.required],
    startDate: ['', [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    endDate: ['', [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
  });

  constructor() {
    this.loadYears();
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected yearSeverity(status: FiscalYear['status']): 'success' | 'warn' | 'secondary' {
    if (status === 'Open') return 'success';
    if (status === 'Closed') return 'warn';
    return 'secondary';
  }

  protected periodSeverity(status: FiscalPeriod['status']): 'success' | 'info' | 'warn' | 'secondary' {
    if (status === 'Open') return 'success';
    if (status === 'SoftClosed') return 'info';
    if (status === 'Closed') return 'warn';
    return 'secondary';
  }

  protected onYearRowSelect(data: FiscalYear | FiscalYear[] | undefined): void {
    if (data && !Array.isArray(data)) {
      this.selectedYear.set(data);
      this.loadPeriods(data.id);
    }
  }

  protected saveYear(): void {
    if (this.yearForm.invalid) {
      return;
    }

    const value = this.yearForm.getRawValue();
    this.creatingYear.set(true);

    this.fiscalYearService
      .create({ code: value.code, name: value.name, startDate: value.startDate, endDate: value.endDate }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.saveYearDialogOpen.set(false);
          this.toastService.success('Fiscal year created.');
          this.yearForm.reset();
          this.creatingYear.set(false);
          this.loadYears();
        },
        error: () => {
          this.toastService.error('Failed to create fiscal year.');
          this.creatingYear.set(false);
        },
      });
  }

  protected savePeriod(fiscalYearId: string): void {
    if (this.periodForm.invalid) {
      return;
    }

    const value = this.periodForm.getRawValue();
    this.creatingPeriod.set(true);

    this.fiscalYearService
      .createPeriod(fiscalYearId, { name: value.name, startDate: value.startDate, endDate: value.endDate }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.savePeriodDialogOpen.set(false);
          this.toastService.success('Fiscal period created.');
          this.periodForm.reset();
          this.creatingPeriod.set(false);
          this.loadPeriods(fiscalYearId);
        },
        error: () => {
          this.toastService.error('Failed to create fiscal period.');
          this.creatingPeriod.set(false);
        },
      });
  }

  protected async closeYear(year: FiscalYear): Promise<void> {
    const retainedEarningsAccountId = this.retainedEarningsAccountId();

    if (!retainedEarningsAccountId) {
      this.toastService.error('Select a Retained Earnings account first.');
      return;
    }

    const confirmed = await this.confirmDialogService.confirm({
      title: 'Close fiscal year',
      message: `Close "${year.name}"? If it has any Revenue or Expense activity, this posts a real Closing Journal Entry transferring the year's Net Income to the Retained Earnings account above.`,
      confirmLabel: 'Close Fiscal Year',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.fiscalYearService.close(year.id, { retainedEarningsAccountId, closingEntryDate: today() }).subscribe({
      next: () => {
        this.toastService.success('Fiscal year closed.');
        this.loadYears();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to close fiscal year.'),
    });
  }

  protected lockYear(year: FiscalYear): void {
    this.fiscalYearService.lock(year.id).subscribe({
      next: () => {
        this.toastService.success('Fiscal year locked.');
        this.loadYears();
      },
      error: () => this.toastService.error('Failed to lock fiscal year.'),
    });
  }

  protected async reopenYear(year: FiscalYear): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Reopen fiscal year',
      message: `Reopen "${year.name}"? This is a high-privilege action and will be recorded in the audit trail.`,
      confirmLabel: 'Reopen',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.fiscalYearService.reopen(year.id).subscribe({
      next: () => {
        this.toastService.success('Fiscal year reopened.');
        this.loadYears();
      },
      error: () => this.toastService.error('Failed to reopen fiscal year.'),
    });
  }

  protected softClosePeriod(fiscalYearId: string, period: FiscalPeriod): void {
    this.fiscalYearService.softClosePeriod(fiscalYearId, period.id).subscribe({
      next: () => {
        this.toastService.success('Fiscal period soft-closed.');
        this.loadPeriods(fiscalYearId);
      },
      error: () => this.toastService.error('Failed to soft-close fiscal period.'),
    });
  }

  protected closePeriod(fiscalYearId: string, period: FiscalPeriod): void {
    this.fiscalYearService.closePeriod(fiscalYearId, period.id).subscribe({
      next: () => {
        this.toastService.success('Fiscal period closed.');
        this.loadPeriods(fiscalYearId);
      },
      error: () => this.toastService.error('Failed to close fiscal period.'),
    });
  }

  protected lockPeriod(fiscalYearId: string, period: FiscalPeriod): void {
    this.fiscalYearService.lockPeriod(fiscalYearId, period.id).subscribe({
      next: () => {
        this.toastService.success('Fiscal period locked.');
        this.loadPeriods(fiscalYearId);
      },
      error: () => this.toastService.error('Failed to lock fiscal period.'),
    });
  }

  protected async reopenPeriod(fiscalYearId: string, period: FiscalPeriod): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Reopen fiscal period',
      message: `Reopen "${period.name}"? This is a high-privilege action and will be recorded in the audit trail.`,
      confirmLabel: 'Reopen',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.fiscalYearService.reopenPeriod(fiscalYearId, period.id).subscribe({
      next: () => {
        this.toastService.success('Fiscal period reopened.');
        this.loadPeriods(fiscalYearId);
      },
      error: () => this.toastService.error('Failed to reopen fiscal period.'),
    });
  }

  private loadYears(): void {
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
  }

  private loadPeriods(fiscalYearId: string): void {
    this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.periods.set(periods));
  }
}
