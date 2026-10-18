import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { startWith } from 'rxjs';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService, type AppError } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-billing-journal-entry-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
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

      <div class="je-page">
        <header class="je-page__header">
          <div>
            <h1>Journal Entries</h1>
            <p class="je-page__subtitle">
              Draft &rarr; Pending Approval &rarr; Approved &rarr; Posted. Lines must target active posting accounts; non-base-currency lines need an exchange rate effective on or before the entry date.
            </p>
          </div>
          <p-button label="New Journal Entry" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <p-dialog header="New Journal Entry" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="je-page__form">
            <div class="je-page__row">
              <label class="je-page__field">
                Fiscal Year <span class="je-page__required" aria-hidden="true">*</span>
                <p-select
                  [options]="fiscalYears()"
                  optionLabel="name"
                  optionValue="id"
                  placeholder="Select fiscal year..."
                  [ngModel]="selectedFiscalYearId()"
                  (ngModelChange)="onFiscalYearChange($event)"
                  [ngModelOptions]="{ standalone: true }"
                />
              </label>
              <label class="je-page__field">
                Fiscal Period <span class="je-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." />
              </label>
              <label class="je-page__field">
                Entry Date <span class="je-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="entryDate" placeholder="YYYY-MM-DD" />
              </label>
            </div>
            <label class="je-page__field">
              Description
              <input pInputText formControlName="description" />
            </label>

            <div class="je-page__lines" formArrayName="lines">
              @for (line of lines.controls; track $index; let i = $index) {
                <div [formGroupName]="i" class="je-page__line">
                  <label class="je-page__field" [attr.for]="'je-line-account-' + i">
                    Account
                    <p-select
                      [inputId]="'je-line-account-' + i"
                      formControlName="accountId"
                      [options]="postingAccounts()"
                      optionLabel="code"
                      optionValue="id"
                      placeholder="Select account..."
                    >
                      <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                      <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                    </p-select>
                  </label>
                  <label class="je-page__field" [attr.for]="'je-line-debit-' + i">
                    Debit
                    <input [id]="'je-line-debit-' + i" pInputText type="number" min="0" step="0.01" formControlName="debitAmount" />
                  </label>
                  <label class="je-page__field" [attr.for]="'je-line-credit-' + i">
                    Credit
                    <input [id]="'je-line-credit-' + i" pInputText type="number" min="0" step="0.01" formControlName="creditAmount" />
                  </label>
                  <label class="je-page__field" [attr.for]="'je-line-currency-' + i">
                    Currency
                    <p-select [inputId]="'je-line-currency-' + i" formControlName="currencyCode" [options]="currencies()" optionLabel="code" optionValue="code" />
                  </label>
                  <label class="je-page__field" [attr.for]="'je-line-cost-center-' + i">
                    Cost Center
                    <p-select [inputId]="'je-line-cost-center-' + i" formControlName="costCenterId" [options]="costCenters()" optionLabel="code" optionValue="id" [showClear]="true" placeholder="None" />
                  </label>
                  <label class="je-page__field" [attr.for]="'je-line-profit-center-' + i">
                    Profit Center
                    <p-select [inputId]="'je-line-profit-center-' + i" formControlName="profitCenterId" [options]="profitCenters()" optionLabel="code" optionValue="id" [showClear]="true" placeholder="None" />
                  </label>
                  <p-button severity="secondary" [text]="true" icon="pi pi-trash" label="Remove" (onClick)="removeLine(i)" />
                </div>
              }
            </div>

            <p-button severity="secondary" [outlined]="true" icon="pi pi-plus" label="Add Line" (onClick)="addLine()" type="button" />

            <div class="je-page__balance" [class.je-page__balance--unbalanced]="!linesBalanced()">
              Total Debit: {{ totalDebit() | number: '1.2-2' }} &mdash; Total Credit: {{ totalCredit() | number: '1.2-2' }}
              @if (!linesBalanced()) {
                <span> (not balanced -- required before Submit)</span>
              }
            </div>

            <div class="je-page__form-actions">
              <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" label="Create Draft" />
            </div>
          </form>
        </p-dialog>

        <p-card header="Entries">
          @if (entries().length === 0) {
            <div class="je-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-book" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No journal entries yet</p>
              <p class="billing-empty__subtitle">Create one using the button above.</p>
            </div>
          } @else {
            <p-table [value]="entries()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Number</th>
                  <th>Date</th>
                  <th>Description</th>
                  <th>Debit</th>
                  <th>Credit</th>
                  <th>Status</th>
                  <th class="je-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-entry>
                <tr>
                  <td class="je-page__number">{{ entry.number }}</td>
                  <td>{{ entry.entryDate }}</td>
                  <td>{{ entry.description }}</td>
                  <td>{{ entry.totalDebit | number: '1.2-2' }}</td>
                  <td>{{ entry.totalCredit | number: '1.2-2' }}</td>
                  <td><p-tag [severity]="statusSeverity(entry.status)" [value]="entry.status" /></td>
                  <td class="je-page__actions-col">
                    @if (entry.status === 'Draft') {
                      <p-button severity="secondary" [text]="true" label="Submit" (onClick)="submit(entry)" />
                      <p-button severity="danger" [text]="true" label="Cancel" (onClick)="cancelEntry(entry)" />
                    }
                    @if (entry.status === 'PendingApproval') {
                      <p-button severity="secondary" [text]="true" label="Approve" (onClick)="approve(entry)" />
                      <p-button severity="danger" [text]="true" label="Cancel" (onClick)="cancelEntry(entry)" />
                    }
                    @if (entry.status === 'Approved') {
                      <p-button severity="secondary" [text]="true" label="Post" (onClick)="post(entry)" />
                    }
                    @if (entry.status === 'Posted') {
                      <p-button severity="danger" [text]="true" label="Reverse" (onClick)="reverse(entry)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>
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
          this.toastService.success('Journal entry created.');
          this.form.reset({ entryDate: today(), description: '' });
          this.lines.clear();
          this.lines.push(this.createLineGroup());
          this.lines.push(this.createLineGroup());
          this.creating.set(false);
          this.loadEntries();
        },
        error: () => {
          this.toastService.error('Failed to create journal entry.');
          this.creating.set(false);
        },
      });
  }

  protected submit(entry: JournalEntrySummary): void {
    this.journalEntryService.submitForApproval(entry.id).subscribe({
      next: () => {
        this.toastService.success('Submitted for approval.');
        this.loadEntries();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected approve(entry: JournalEntrySummary): void {
    this.journalEntryService.approve(entry.id).subscribe({
      next: () => {
        this.toastService.success('Journal entry approved.');
        this.loadEntries();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to approve journal entry.'),
    });
  }

  protected post(entry: JournalEntrySummary): void {
    this.journalEntryService.post(entry.id).subscribe({
      next: () => {
        this.toastService.success('Journal entry posted.');
        this.loadEntries();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected async cancelEntry(entry: JournalEntrySummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Cancel journal entry',
      message: `Cancel entry "${entry.number}"? This cannot be undone.`,
      confirmLabel: 'Cancel Entry',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.journalEntryService.cancel(entry.id).subscribe({
      next: () => {
        this.toastService.success('Journal entry cancelled.');
        this.loadEntries();
      },
      error: () => this.toastService.error('Failed to cancel journal entry.'),
    });
  }

  protected async reverse(entry: JournalEntrySummary): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: 'Reverse journal entry',
      message: `Reverse "${entry.number}"? A new offsetting entry will be created and posted immediately into the same period, dated today.`,
      confirmLabel: 'Reverse',
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.journalEntryService
      .reverse(entry.id, { fiscalPeriodId: entry.fiscalPeriodId, entryDate: today(), description: `Reversal of ${entry.number}` }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success('Journal entry reversed.');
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
