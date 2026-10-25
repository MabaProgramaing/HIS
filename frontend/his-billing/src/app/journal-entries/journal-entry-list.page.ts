import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { startWith } from 'rxjs';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  ToastService,
  type AppError,
  type DataTableColumn,
  type DataTableRowAction,
  localDateKey,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { Currency } from '../currencies/currency.models';
import { CurrencyService } from '../currencies/currency.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { ProfitCenter } from '../profit-centers/profit-center.models';
import { ProfitCenterService } from '../profit-centers/profit-center.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { JournalEntrySummary, JournalEntryStatus } from './journal-entry.models';
import { JournalEntryService } from './journal-entry.service';

const ISO_DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-journal-entry-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DataTableCellDirective,
    DataTableComponent,
    DecimalPipe,
    DialogModule,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="je-page">
        <header class="je-page__header">
          <div>
            <h1>{{ 'journalEntries.title' | translate }}</h1>
            <p class="je-page__subtitle">{{ 'journalEntries.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'journalEntries.newEntry' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <p-dialog [header]="'journalEntries.newEntry' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="je-page__form">
            <div class="je-page__row">
              <label class="je-page__field">
                {{ 'journalEntries.form.fiscalYear' | translate }} <span class="je-page__required" aria-hidden="true">*</span>
                <p-select
                  [options]="fiscalYears()"
                  optionLabel="name"
                  optionValue="id"
                  [placeholder]="'journalEntries.form.selectFiscalYear' | translate"
                  [ngModel]="selectedFiscalYearId()"
                  (ngModelChange)="onFiscalYearChange($event)"
                  [ngModelOptions]="{ standalone: true }"
                />
              </label>
              <label class="je-page__field">
                {{ 'journalEntries.form.fiscalPeriod' | translate }} <span class="je-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'journalEntries.form.selectPeriod' | translate" />
              </label>
              <label class="je-page__field">
                {{ 'journalEntries.form.entryDate' | translate }} <span class="je-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="entryDate" placeholder="YYYY-MM-DD" />
              </label>
            </div>
            <label class="je-page__field">
              {{ 'common.description' | translate }}
              <input pInputText formControlName="description" />
            </label>

            <div class="je-page__lines" formArrayName="lines">
              @for (line of lines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="je-page__line">
                  <label class="je-page__field" [attr.for]="'je-line-account-' + i">
                    {{ 'common.account' | translate }}
                    <p-select
                      [inputId]="'je-line-account-' + i"
                      formControlName="accountId"
                      [options]="postingAccounts()"
                      optionLabel="code"
                      optionValue="id"
                      [placeholder]="'journalEntries.form.selectAccount' | translate"
                    >
                      <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                      <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                    </p-select>
                  </label>
                  <label class="je-page__field" [attr.for]="'je-line-debit-' + i">
                    {{ 'common.debit' | translate }}
                    <input [id]="'je-line-debit-' + i" pInputText type="number" min="0" step="0.01" formControlName="debitAmount" />
                  </label>
                  <label class="je-page__field" [attr.for]="'je-line-credit-' + i">
                    {{ 'common.credit' | translate }}
                    <input [id]="'je-line-credit-' + i" pInputText type="number" min="0" step="0.01" formControlName="creditAmount" />
                  </label>
                  <label class="je-page__field" [attr.for]="'je-line-currency-' + i">
                    {{ 'common.currency' | translate }}
                    <p-select [inputId]="'je-line-currency-' + i" formControlName="currencyCode" [options]="currencies()" optionLabel="code" optionValue="code" />
                  </label>
                  <label class="je-page__field" [attr.for]="'je-line-cost-center-' + i">
                    {{ 'journalEntries.form.costCenter' | translate }}
                    <p-select [inputId]="'je-line-cost-center-' + i" formControlName="costCenterId" [options]="costCenters()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'common.none' | translate" />
                  </label>
                  <label class="je-page__field" [attr.for]="'je-line-profit-center-' + i">
                    {{ 'journalEntries.form.profitCenter' | translate }}
                    <p-select [inputId]="'je-line-profit-center-' + i" formControlName="profitCenterId" [options]="profitCenters()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'common.none' | translate" />
                  </label>
                  <p-button severity="secondary" [text]="true" icon="pi pi-trash" [label]="'common.remove' | translate" (onClick)="removeLine(i)" />
                </div>
              }
            </div>

            <p-button severity="secondary" [outlined]="true" icon="pi pi-plus" [label]="'journalEntries.form.addLine' | translate" (onClick)="addLine()" type="button" />

            <div class="je-page__balance" [class.je-page__balance--unbalanced]="!linesBalanced()">
              {{ 'journalEntries.form.totals' | translate: { debit: (totalDebit() | number: '1.2-2'), credit: (totalCredit() | number: '1.2-2') } }}
              @if (!linesBalanced()) {
                <span> {{ 'journalEntries.form.notBalanced' | translate }}</span>
              }
            </div>

            <div class="je-page__form-actions">
              <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" [label]="'journalEntries.form.createDraft' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="entries()"
          [columns]="entryColumns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'journalEntries.entries' | translate"
          [rowActions]="entryRowActions()"
        >
          <ng-template glCell="status" let-entry>
            <p-tag [severity]="statusSeverity(entry.status)" [value]="('journalEntries.status.' + entry.status) | translate" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './journal-entry-list.page.scss',
})
export class JournalEntryListPage {
  private readonly journalEntryService = inject(JournalEntryService);
  private readonly accountService = inject(AccountService);
  private readonly currencyService = inject(CurrencyService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly profitCenterService = inject(ProfitCenterService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly entries = signal<JournalEntrySummary[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly profitCenters = signal<ProfitCenter[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly creating = signal(false);

  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));
  protected readonly baseCurrency = computed(() => this.currencies().find((c) => c.isBaseCurrency) ?? null);

  protected readonly form = this.formBuilder.nonNullable.group({
    fiscalPeriodId: [null as string | null, Validators.required],
    entryDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    description: [''],
    lines: this.formBuilder.array([this.createLineGroup(), this.createLineGroup()]),
  });

  protected get lines(): FormArray {
    return this.form.controls.lines;
  }

  private readonly lineValues = toSignal(this.form.controls.lines.valueChanges.pipe(startWith(this.form.controls.lines.value)), {
    initialValue: this.form.controls.lines.value,
  });

  protected readonly totalDebit = computed(() => this.lineValues().reduce((sum, line) => sum + (Number(line.debitAmount) || 0), 0));
  protected readonly totalCredit = computed(() => this.lineValues().reduce((sum, line) => sum + (Number(line.creditAmount) || 0), 0));
  protected readonly linesBalanced = computed(() => this.totalDebit() === this.totalCredit() && this.totalDebit() > 0);

  protected readonly entryColumns = computed<DataTableColumn<JournalEntrySummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('journalEntries.columns.number'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'date', header: this.translate.instant('common.date'), cell: (row) => row.entryDate },
      { key: 'description', header: this.translate.instant('common.description'), cell: (row) => row.description ?? '' },
      { key: 'debit', header: this.translate.instant('common.debit'), cell: (row) => row.totalDebit.toFixed(2) },
      { key: 'credit', header: this.translate.instant('common.credit'), cell: (row) => row.totalCredit.toFixed(2) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly entryRowActions = computed<DataTableRowAction<JournalEntrySummary>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-send', label: this.translate.instant('common.submit'), visible: (row) => row.status === 'Draft', onClick: (row) => this.submit(row) },
      { icon: 'pi pi-check', label: this.translate.instant('common.approve'), visible: (row) => row.status === 'PendingApproval', onClick: (row) => this.approve(row) },
      { icon: 'pi pi-upload', label: this.translate.instant('common.post'), visible: (row) => row.status === 'Approved', onClick: (row) => this.post(row) },
      {
        icon: 'pi pi-times',
        label: this.translate.instant('common.cancel'),
        severity: 'danger',
        visible: (row) => row.status === 'Draft' || row.status === 'PendingApproval',
        onClick: (row) => this.cancelEntry(row),
      },
      {
        icon: 'pi pi-replay',
        label: this.translate.instant('journalEntries.actions.reverse'),
        severity: 'danger',
        visible: (row) => row.status === 'Posted',
        onClick: (row) => this.reverse(row),
      },
    ];
  });

  constructor() {
    this.loadEntries();
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
    this.costCenterService.list(false).subscribe((costCenters) => this.costCenters.set(costCenters));
    this.profitCenterService.list(false).subscribe((profitCenters) => this.profitCenters.set(profitCenters));
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected statusSeverity(status: JournalEntryStatus): 'secondary' | 'info' | 'warn' | 'success' | 'danger' {
    switch (status) {
      case 'Draft':
        return 'secondary';
      case 'PendingApproval':
        return 'info';
      case 'Approved':
        return 'warn';
      case 'Posted':
        return 'success';
      case 'Reversed':
        return 'danger';
      default:
        return 'secondary';
    }
  }

  protected onFiscalYearChange(fiscalYearId: string | null): void {
    this.selectedFiscalYearId.set(fiscalYearId);
    this.form.patchValue({ fiscalPeriodId: null });

    if (fiscalYearId) {
      this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.fiscalPeriods.set(periods));
    } else {
      this.fiscalPeriods.set([]);
    }
  }

  protected addLine(): void {
    this.lines.push(this.createLineGroup());
  }

  protected removeLine(index: number): void {
    if (this.lines.length > 1) {
      this.lines.removeAt(index);
    }
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.fiscalPeriodId === null) {
      return;
    }

    this.creating.set(true);

    this.journalEntryService
      .create(
        {
          fiscalPeriodId: value.fiscalPeriodId,
          entryDate: value.entryDate,
          description: value.description || null,
          lines: value.lines
            .filter((line) => line.accountId !== null && line.currencyCode !== null)
            .map((line) => ({
              accountId: line.accountId as string,
              debitAmount: line.debitAmount || 0,
              creditAmount: line.creditAmount || 0,
              currencyCode: line.currencyCode as string,
              description: null,
              costCenterId: line.costCenterId,
              profitCenterId: line.profitCenterId,
            })),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveDialogOpen.set(false);
          this.toastService.success(this.translate.instant('journalEntries.toast.created'));
          this.form.reset({ entryDate: today(), description: '' });
          this.lines.clear();
          this.lines.push(this.createLineGroup());
          this.lines.push(this.createLineGroup());
          this.creating.set(false);
          this.loadEntries();
        },
        error: () => {
          this.toastService.error(this.translate.instant('journalEntries.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected submit(entry: JournalEntrySummary): void {
    this.journalEntryService.submitForApproval(entry.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('journalEntries.toast.submitted'));
        this.loadEntries();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected approve(entry: JournalEntrySummary): void {
    this.journalEntryService.approve(entry.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('journalEntries.toast.approved'));
        this.loadEntries();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('journalEntries.toast.approveFailed')),
    });
  }

  protected post(entry: JournalEntrySummary): void {
    this.journalEntryService.post(entry.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('journalEntries.toast.posted'));
        this.loadEntries();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected async cancelEntry(entry: JournalEntrySummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('journalEntries.confirmCancel.title'),
      message: this.translate.instant('journalEntries.confirmCancel.message', { number: entry.number }),
      confirmLabel: this.translate.instant('journalEntries.confirmCancel.confirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.journalEntryService.cancel(entry.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('journalEntries.toast.cancelled'));
        this.loadEntries();
      },
      error: () => this.toastService.error(this.translate.instant('journalEntries.toast.cancelFailed')),
    });
  }

  protected async reverse(entry: JournalEntrySummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('journalEntries.confirmReverse.title'),
      message: this.translate.instant('journalEntries.confirmReverse.message', { number: entry.number }),
      confirmLabel: this.translate.instant('journalEntries.actions.reverse'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.journalEntryService
      .reverse(entry.id, { fiscalPeriodId: entry.fiscalPeriodId, entryDate: today(), description: `Reversal of ${entry.number}` }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('journalEntries.toast.reversed'));
          this.loadEntries();
        },
        error: (err: AppError) => this.toastService.error(err.detail),
      });
  }

  private createLineGroup() {
    return this.formBuilder.group({
      accountId: [null as string | null, Validators.required],
      debitAmount: [0, [Validators.min(0)]],
      creditAmount: [0, [Validators.min(0)]],
      currencyCode: [this.baseCurrency()?.code ?? null, Validators.required],
      costCenterId: [null as string | null],
      profitCenterId: [null as string | null],
    });
  }

  private loadEntries(): void {
    this.journalEntryService.list().subscribe((entries) => this.entries.set(entries));
  }
}
