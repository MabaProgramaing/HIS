import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService, localDateKey } from '@greenland/his-shared';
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
  return localDateKey();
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
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="fiscal-page">
        <header class="fiscal-page__header">
          <div>
            <h1>{{ 'fiscalYears.title' | translate }}</h1>
            <p class="fiscal-page__subtitle">{{ 'fiscalYears.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'fiscalYears.newFiscalYear' | translate" icon="pi pi-plus" (onClick)="saveYearDialogOpen.set(true)" />
        </header>

        <div class="fiscal-page__grid">
          <p-dialog [header]="'fiscalYears.newFiscalYear' | translate" [modal]="true" [(visible)]="saveYearDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="yearForm" (ngSubmit)="saveYear()" class="fiscal-page__form">
              <label class="fiscal-page__field">
                {{ 'common.code' | translate }} <span class="fiscal-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="FY2026" />
              </label>
              <label class="fiscal-page__field">
                {{ 'common.name' | translate }} <span class="fiscal-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" [placeholder]="'fiscalYears.yearNamePlaceholder' | translate" />
              </label>
              <label class="fiscal-page__field">
                {{ 'fiscalYears.startDate' | translate }} <span class="fiscal-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="startDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="fiscal-page__field">
                {{ 'fiscalYears.endDate' | translate }} <span class="fiscal-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="endDate" placeholder="YYYY-MM-DD" />
              </label>
              <div class="fiscal-page__form-actions">
                <p-button type="submit" [loading]="creatingYear()" [disabled]="yearForm.invalid" [label]="'fiscalYears.addFiscalYear' | translate" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="fiscal-page__card-header">
                <span class="fiscal-page__card-title">{{ 'fiscalYears.fiscalYears' | translate }}</span>
              </div>
            </ng-template>

            <label class="fiscal-page__field">
              {{ 'fiscalYears.retainedEarningsAccount' | translate }}
              <p-select [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'fiscalYears.selectAccount' | translate" [ngModel]="retainedEarningsAccountId()" (ngModelChange)="retainedEarningsAccountId.set($event)" [ngModelOptions]="{ standalone: true }">
                <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
              </p-select>
            </label>

            @if (fiscalYears().length === 0) {
              <div class="fiscal-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-calendar" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'fiscalYears.noYearsTitle' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'fiscalYears.noYearsSubtitle' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="fiscalYears()" selectionMode="single" [selection]="selectedYear()" dataKey="id" styleClass="billing-table" (onRowSelect)="onYearRowSelect($event.data)">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'fiscalYears.start' | translate }}</th>
                    <th>{{ 'fiscalYears.end' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="fiscal-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-year>
                  <tr [pSelectableRow]="year">
                    <td class="fiscal-page__code">{{ year.code }}</td>
                    <td>{{ year.name }}</td>
                    <td>{{ year.startDate }}</td>
                    <td>{{ year.endDate }}</td>
                    <td><p-tag [severity]="yearSeverity(year.status)" [value]="('fiscalYears.status.' + year.status) | translate" /></td>
                    <td class="fiscal-page__actions-col">
                      @if (year.status === 'Open') {
                        <p-button severity="secondary" [text]="true" [label]="'common.close' | translate" (onClick)="closeYear(year)" />
                      }
                      @if (year.status === 'Closed') {
                        <p-button severity="secondary" [text]="true" [label]="'fiscalYears.reopen' | translate" (onClick)="reopenYear(year)" />
                        <p-button severity="secondary" [text]="true" [label]="'fiscalYears.lock' | translate" (onClick)="lockYear(year)" />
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
              <p-button [label]="'fiscalYears.newFiscalPeriod' | translate" icon="pi pi-plus" (onClick)="savePeriodDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'fiscalYears.newFiscalPeriod' | translate" [modal]="true" [(visible)]="savePeriodDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="fiscal-page__hint">{{ 'fiscalYears.periodsWithin' | translate: { name: year.name } }}</p>
              <form [formGroup]="periodForm" (ngSubmit)="savePeriod(year.id)" class="fiscal-page__form">
                <label class="fiscal-page__field">
                  {{ 'common.name' | translate }} <span class="fiscal-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="name" [placeholder]="'fiscalYears.periodNamePlaceholder' | translate" />
                </label>
                <label class="fiscal-page__field">
                  {{ 'fiscalYears.startDate' | translate }} <span class="fiscal-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="startDate" placeholder="YYYY-MM-DD" />
                </label>
                <label class="fiscal-page__field">
                  {{ 'fiscalYears.endDate' | translate }} <span class="fiscal-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="endDate" placeholder="YYYY-MM-DD" />
                </label>
                <div class="fiscal-page__form-actions">
                  <p-button type="submit" [loading]="creatingPeriod()" [disabled]="periodForm.invalid" [label]="'fiscalYears.addPeriod' | translate" />
                </div>
              </form>
            </p-dialog>

            <p-card>
              <ng-template #header>
                <div class="fiscal-page__card-header">
                  <span class="fiscal-page__card-title">{{ 'fiscalYears.periodsIn' | translate: { name: year.name } }}</span>
                </div>
              </ng-template>

              @if (periods().length === 0) {
                <div class="fiscal-page__empty">
                  <span class="billing-empty__icon"><i class="pi pi-calendar-clock" aria-hidden="true"></i></span>
                  <p class="billing-empty__title">{{ 'fiscalYears.noPeriodsTitle' | translate }}</p>
                  <p class="billing-empty__subtitle">{{ 'fiscalYears.noPeriodsSubtitle' | translate }}</p>
                </div>
              } @else {
                <ul class="fiscal-page__list">
                  @for (period of periods(); track period.id) {
                    <li class="fiscal-page__list-row">
                      <span class="fiscal-page__period-name">
                        <span>{{ period.name }}</span>
                        <span class="fiscal-page__dates">{{ period.startDate }} -- {{ period.endDate }}</span>
                        <p-tag [severity]="periodSeverity(period.status)" [value]="('fiscalYears.status.' + period.status) | translate" />
                      </span>
                      <span>
                        @if (period.status === 'Open') {
                          <p-button severity="secondary" [text]="true" [label]="'fiscalYears.softClose' | translate" (onClick)="softClosePeriod(year.id, period)" />
                          <p-button severity="secondary" [text]="true" [label]="'common.close' | translate" (onClick)="closePeriod(year.id, period)" />
                        }
                        @if (period.status === 'SoftClosed') {
                          <p-button severity="secondary" [text]="true" [label]="'common.close' | translate" (onClick)="closePeriod(year.id, period)" />
                        }
                        @if (period.status === 'Closed') {
                          <p-button severity="secondary" [text]="true" [label]="'fiscalYears.reopen' | translate" (onClick)="reopenPeriod(year.id, period)" />
                          <p-button severity="secondary" [text]="true" [label]="'fiscalYears.lock' | translate" (onClick)="lockPeriod(year.id, period)" />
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
  private readonly translate = inject(TranslateService);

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
          this.toastService.success(this.translate.instant('fiscalYears.yearCreated'));
          this.yearForm.reset();
          this.creatingYear.set(false);
          this.loadYears();
        },
        error: () => {
          this.toastService.error(this.translate.instant('fiscalYears.yearCreateFailed'));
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
          this.toastService.success(this.translate.instant('fiscalYears.periodCreated'));
          this.periodForm.reset();
          this.creatingPeriod.set(false);
          this.loadPeriods(fiscalYearId);
        },
        error: () => {
          this.toastService.error(this.translate.instant('fiscalYears.periodCreateFailed'));
          this.creatingPeriod.set(false);
        },
      });
  }

  protected async closeYear(year: FiscalYear): Promise<void> {
    const retainedEarningsAccountId = this.retainedEarningsAccountId();

    if (!retainedEarningsAccountId) {
      this.toastService.error(this.translate.instant('fiscalYears.selectRetainedEarningsFirst'));
      return;
    }

    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('fiscalYears.closeYearTitle'),
      message: this.translate.instant('fiscalYears.closeYearMessage', { name: year.name }),
      confirmLabel: this.translate.instant('fiscalYears.closeYearConfirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.fiscalYearService.close(year.id, { retainedEarningsAccountId, closingEntryDate: today() }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('fiscalYears.yearClosed'));
        this.loadYears();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('fiscalYears.yearCloseFailed')),
    });
  }

  protected lockYear(year: FiscalYear): void {
    this.fiscalYearService.lock(year.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('fiscalYears.yearLocked'));
        this.loadYears();
      },
      error: () => this.toastService.error(this.translate.instant('fiscalYears.yearLockFailed')),
    });
  }

  protected async reopenYear(year: FiscalYear): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('fiscalYears.reopenYearTitle'),
      message: this.translate.instant('fiscalYears.reopenMessage', { name: year.name }),
      confirmLabel: this.translate.instant('fiscalYears.reopen'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.fiscalYearService.reopen(year.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('fiscalYears.yearReopened'));
        this.loadYears();
      },
      error: () => this.toastService.error(this.translate.instant('fiscalYears.yearReopenFailed')),
    });
  }

  protected softClosePeriod(fiscalYearId: string, period: FiscalPeriod): void {
    this.fiscalYearService.softClosePeriod(fiscalYearId, period.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('fiscalYears.periodSoftClosed'));
        this.loadPeriods(fiscalYearId);
      },
      error: () => this.toastService.error(this.translate.instant('fiscalYears.periodSoftCloseFailed')),
    });
  }

  protected closePeriod(fiscalYearId: string, period: FiscalPeriod): void {
    this.fiscalYearService.closePeriod(fiscalYearId, period.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('fiscalYears.periodClosed'));
        this.loadPeriods(fiscalYearId);
      },
      error: () => this.toastService.error(this.translate.instant('fiscalYears.periodCloseFailed')),
    });
  }

  protected lockPeriod(fiscalYearId: string, period: FiscalPeriod): void {
    this.fiscalYearService.lockPeriod(fiscalYearId, period.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('fiscalYears.periodLocked'));
        this.loadPeriods(fiscalYearId);
      },
      error: () => this.toastService.error(this.translate.instant('fiscalYears.periodLockFailed')),
    });
  }

  protected async reopenPeriod(fiscalYearId: string, period: FiscalPeriod): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('fiscalYears.reopenPeriodTitle'),
      message: this.translate.instant('fiscalYears.reopenMessage', { name: period.name }),
      confirmLabel: this.translate.instant('fiscalYears.reopen'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.fiscalYearService.reopenPeriod(fiscalYearId, period.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('fiscalYears.periodReopened'));
        this.loadPeriods(fiscalYearId);
      },
      error: () => this.toastService.error(this.translate.instant('fiscalYears.periodReopenFailed')),
    });
  }

  private loadYears(): void {
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
  }

  private loadPeriods(fiscalYearId: string): void {
    this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.periods.set(periods));
  }
}
