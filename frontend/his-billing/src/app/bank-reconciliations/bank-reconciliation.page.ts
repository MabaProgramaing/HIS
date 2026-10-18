import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { MultiSelectModule } from 'primeng/multiselect';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { BankAccount } from '../bank-accounts/bank-account.models';
import { BankAccountService } from '../bank-accounts/bank-account.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { BankReconciliation, BankReconciliationSummary } from './bank-reconciliation.models';
import { BankReconciliationService } from './bank-reconciliation.service';

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

/** The Excel import path's file bytes travel to the API as Base64 text, the same seam the backend's
 * `IBankStatementParser` shares with plain-text CSV content. */
function arrayBufferToBase64(buffer: ArrayBuffer): string {
  let binary = '';
  const bytes = new Uint8Array(buffer);

  for (const byte of bytes) {
    binary += String.fromCharCode(byte);
  }

  return btoa(binary);
}

@Component({
  selector: 'his-billing-bank-reconciliation-page',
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
    MultiSelectModule,
    SelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="brec-page">
        <header class="brec-page__header">
          <div>
            <h1>Bank Reconciliation</h1>
            <p class="brec-page__subtitle">Match a bank account's own transactions against a real, manually-entered bank statement (spec §34). <strong>Adjusted Bank Balance</strong> takes the statement's ending balance and adds back deposits/subtracts withdrawals the books already show but the bank hasn't cleared yet; it should equal <strong>Book Balance</strong> (the GL account's own running balance) once everything real is matched.</p>
          </div>
        </header>

        <p-card header="Select Bank Account">
          <label class="brec-page__field">
            Bank Account
            <p-select [options]="bankAccounts()" optionLabel="code" optionValue="id" placeholder="Select bank account..." [ngModel]="selectedBankAccountId()" (ngModelChange)="onSelectBankAccount($event)" [ngModelOptions]="{ standalone: true }">
              <ng-template #selectedItem let-selected>{{ bankAccountLabel(selected) }}</ng-template>
              <ng-template #item let-option>{{ bankAccountLabel(option) }}</ng-template>
            </p-select>
          </label>
        </p-card>

        @if (selectedBankAccountId() !== null) {
          <div class="billing-actions-row">
            <p-button label="New Reconciliation" icon="pi pi-plus" (onClick)="createReconciliationDialogOpen.set(true)" />
          </div>
          <p-dialog header="New Reconciliation" [modal]="true" [(visible)]="createReconciliationDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="createForm" (ngSubmit)="createReconciliation()" class="brec-page__form">
              <div class="brec-page__row">
                <label class="brec-page__field">
                  Statement Date <span class="brec-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="statementDate" placeholder="YYYY-MM-DD" />
                </label>
                <label class="brec-page__field">
                  Statement Ending Balance <span class="brec-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" step="0.01" formControlName="statementEndingBalance" />
                </label>
              </div>
              <div class="brec-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="creating()" [disabled]="createForm.invalid" label="Start Reconciliation" />
              </div>
            </form>
          </p-dialog>

          <p-card header="Reconciliation Sessions">
            @if (reconciliations().length === 0) {
              <div class="brec-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No reconciliation sessions yet</p>
                <p class="billing-empty__subtitle">Start one using the button above.</p>
              </div>
            } @else {
              <p-table [value]="reconciliations()" dataKey="id" styleClass="billing-table" selectionMode="single" [(selection)]="selectedSummary" (onRowSelect)="onSelectReconciliation($event.data)">
                <ng-template #header>
                  <tr>
                    <th>Statement Date</th>
                    <th>Ending Balance</th>
                    <th>Status</th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr [pSelectableRow]="row">
                    <td>{{ row.statementDate }}</td>
                    <td>{{ row.statementEndingBalance | number: '1.2-2' }}</td>
                    <td><p-tag [severity]="row.status === 'Completed' ? 'success' : 'info'" [value]="row.status" /></td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        }

        @if (reconciliation() !== null) {
          <p-card [header]="'Balances -- ' + reconciliation()!.statementDate">
            <div class="brec-page__balances">
              <div class="brec-page__balance-card">
                <span class="brec-page__balance-label">Book Balance</span>
                <span class="brec-page__balance-value">{{ reconciliation()!.bookBalance | number: '1.2-2' }}</span>
              </div>
              <div class="brec-page__balance-card">
                <span class="brec-page__balance-label">Statement Ending Balance</span>
                <span class="brec-page__balance-value">{{ reconciliation()!.statementEndingBalance | number: '1.2-2' }}</span>
              </div>
              <div class="brec-page__balance-card">
                <span class="brec-page__balance-label">Adjusted Bank Balance</span>
                <span class="brec-page__balance-value">{{ reconciliation()!.adjustedBankBalance | number: '1.2-2' }}</span>
              </div>
              <div class="brec-page__balance-card" [class.brec-page__balance-card--off]="reconciliation()!.difference !== 0">
                <span class="brec-page__balance-label">Difference</span>
                <span class="brec-page__balance-value">{{ reconciliation()!.difference | number: '1.2-2' }}</span>
              </div>
            </div>
            @if (reconciliation()!.status === 'InProgress') {
              <div class="brec-page__form-actions">
                <span></span>
                <p-button [loading]="completing()" label="Mark Complete" severity="secondary" (onClick)="complete()" />
              </div>
            }
          </p-card>

          @if (reconciliation()!.status === 'InProgress') {
            <div class="billing-actions-row">
              <p-button label="Add Statement Line" icon="pi pi-plus" (onClick)="addLineDialogOpen.set(true)" />
            </div>
            <p-dialog header="Add Statement Line" [modal]="true" [(visible)]="addLineDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="brec-page__subtitle">Enter one line straight from the real bank statement. Amount is signed from the bank's point of view -- positive for a deposit/credit, negative for a withdrawal/debit.</p>
              <form [formGroup]="lineForm" (ngSubmit)="addLine()" class="brec-page__form">
                <div class="brec-page__row">
                  <label class="brec-page__field">
                    Date <span class="brec-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="transactionDate" placeholder="YYYY-MM-DD" />
                  </label>
                  <label class="brec-page__field">
                    Amount (signed) <span class="brec-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" step="0.01" formControlName="amount" />
                  </label>
                  <label class="brec-page__field">
                    Description
                    <input pInputText formControlName="description" />
                  </label>
                </div>
                <div class="brec-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="addingLine()" [disabled]="lineForm.invalid" label="Add Line" />
                </div>
              </form>
            </p-dialog>
          }

          @if (reconciliation()!.status === 'InProgress') {
            <p-card header="Import Statement Lines">
              <p class="brec-page__subtitle">Bulk-import lines from a CSV or Excel (.xlsx) file (spec §35) -- expects a header row followed by <code>Date,Description,Amount,ReferenceNumber</code> columns (Date as YYYY-MM-DD or a real date cell, Amount signed from the bank's point of view, ReferenceNumber optional). All-or-nothing: if any row is invalid, nothing is imported.</p>
              <div class="brec-page__form-actions">
                <input type="file" accept=".csv,text/csv,.xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" (change)="onImportFileSelected($event)" />
                <p-button [loading]="importing()" [disabled]="importFile() === null" label="Import" severity="secondary" (onClick)="importStatementFile()" />
              </div>
            </p-card>
          }

          <p-card header="Statement Lines">
            @if (reconciliation()!.statementLines.length === 0) {
              <div class="brec-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-file" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No statement lines yet</p>
                <p class="billing-empty__subtitle">Add one using the button above.</p>
              </div>
            } @else {
              <p-table [value]="reconciliation()!.statementLines" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Date</th>
                    <th>Description</th>
                    <th class="brec-page__amount-col">Amount</th>
                    <th>Matched Transaction</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-line>
                  <tr>
                    <td>{{ line.transactionDate }}</td>
                    <td>{{ line.description || '—' }}</td>
                    <td class="brec-page__amount-col">{{ line.amount | number: '1.2-2' }}</td>
                    <td>
                      @if (line.matches.length > 0) {
                        <div class="brec-page__matches">
                          @for (m of line.matches; track m.bankTransactionId) {
                            <p-tag severity="success" [value]="m.number + ' (' + m.type + ')'" />
                          }
                        </div>
                      } @else if (reconciliation()!.status === 'InProgress') {
                        <div class="brec-page__match-picker">
                          <p-multiselect
                            [options]="reconciliation()!.unmatchedTransactions"
                            optionLabel="number"
                            optionValue="id"
                            display="chip"
                            [filter]="true"
                            placeholder="Select transaction(s) to match..."
                            [ngModel]="selectedForLine(line.id)"
                            (ngModelChange)="setSelectionForLine(line.id, $event)"
                            [ngModelOptions]="{ standalone: true }"
                          >
                            <ng-template #item let-option>{{ option.number }} -- {{ option.type }} ({{ option.amount | number: '1.2-2' }})</ng-template>
                          </p-multiselect>
                          <p-button [text]="true" label="Match" [disabled]="selectedForLine(line.id).length === 0" (onClick)="match(line.id)" />
                        </div>
                      } @else {
                        <span>—</span>
                      }
                    </td>
                    <td>
                      @if (line.matches.length > 0 && reconciliation()!.status === 'InProgress') {
                        <p-button severity="secondary" [text]="true" label="Unmatch" (onClick)="unmatch(line.id)" />
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>

          <p-card header="Outstanding (Unmatched) Transactions">
            <p class="brec-page__subtitle">These are already in the books but not yet matched to a statement line -- deposits or withdrawals the bank hasn't cleared yet, or a real gap worth investigating.</p>
            @if (reconciliation()!.unmatchedTransactions.length === 0) {
              <div class="brec-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-check" aria-hidden="true"></i></span>
                <p class="billing-empty__title">Nothing outstanding</p>
              </div>
            } @else {
              <p-table [value]="reconciliation()!.unmatchedTransactions" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Number</th>
                    <th>Date</th>
                    <th>Type</th>
                    <th class="brec-page__amount-col">Amount</th>
                  </tr>
                </ng-template>
                <ng-template #body let-tx>
                  <tr>
                    <td class="brec-page__code">{{ tx.number }}</td>
                    <td>{{ tx.transactionDate }}</td>
                    <td>{{ tx.type }}</td>
                    <td class="brec-page__amount-col">{{ tx.amount | number: '1.2-2' }}</td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './bank-reconciliation.page.scss',
})
export class BankReconciliationPage {
  private readonly bankAccountService = inject(BankAccountService);
  private readonly reconciliationService = inject(BankReconciliationService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly createReconciliationDialogOpen = signal(false);
  protected readonly addLineDialogOpen = signal(false);
  protected readonly bankAccounts = signal<BankAccount[]>([]);
  protected readonly selectedBankAccountId = signal<string | null>(null);
  protected readonly reconciliations = signal<BankReconciliationSummary[]>([]);
  protected readonly selectedSummary = signal<BankReconciliationSummary | null>(null);
  protected readonly reconciliation = signal<BankReconciliation | null>(null);
  protected readonly creating = signal(false);
  protected readonly addingLine = signal(false);
  protected readonly completing = signal(false);
  protected readonly importing = signal(false);
  protected readonly importFile = signal<File | null>(null);
  private readonly pendingMatchSelections = signal<Record<string, string[]>>({});

  protected readonly createForm = this.formBuilder.nonNullable.group({
    statementDate: [today(), Validators.required],
    statementEndingBalance: [null as number | null, Validators.required],
  });

  protected readonly lineForm = this.formBuilder.nonNullable.group({
    transactionDate: [today(), Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(-1000000000), Validators.max(1000000000)]],
    description: [''],
  });

  constructor() {
    this.bankAccountService.list(true).subscribe((bankAccounts) => this.bankAccounts.set(bankAccounts));
  }

  protected bankAccountLabel(bankAccount: BankAccount | undefined): string {
    return bankAccount ? `${bankAccount.code} -- ${bankAccount.name}` : '';
  }

  protected onSelectBankAccount(bankAccountId: string | null): void {
    this.selectedBankAccountId.set(bankAccountId);
    this.selectedSummary.set(null);
    this.reconciliation.set(null);

    if (bankAccountId !== null) {
      this.reconciliationService.list(bankAccountId).subscribe((reconciliations) => this.reconciliations.set(reconciliations));
    } else {
      this.reconciliations.set([]);
    }
  }

  protected onSelectReconciliation(summary: BankReconciliationSummary | BankReconciliationSummary[] | undefined): void {
    if (!summary || Array.isArray(summary)) {
      return;
    }

    this.selectedSummary.set(summary);
    this.loadReconciliation(summary.id);
  }

  protected createReconciliation(): void {
    const bankAccountId = this.selectedBankAccountId();

    if (this.createForm.invalid || bankAccountId === null) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (value.statementEndingBalance === null) {
      return;
    }

    this.creating.set(true);

    this.reconciliationService
      .create({ bankAccountId, statementDate: value.statementDate, statementEndingBalance: value.statementEndingBalance }, crypto.randomUUID())
      .subscribe({
        next: (created) => {
          this.createReconciliationDialogOpen.set(false);
          this.toastService.success('Reconciliation started.');
          this.createForm.reset({ statementDate: today(), statementEndingBalance: null });
          this.creating.set(false);
          this.reconciliationService.list(bankAccountId).subscribe((reconciliations) => this.reconciliations.set(reconciliations));
          this.loadReconciliation(created.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to start reconciliation.');
          this.creating.set(false);
        },
      });
  }

  protected addLine(): void {
    const reconciliation = this.reconciliation();

    if (this.lineForm.invalid || reconciliation === null) {
      return;
    }

    const value = this.lineForm.getRawValue();

    if (value.amount === null) {
      return;
    }

    this.addingLine.set(true);

    this.reconciliationService
      .addStatementLine(reconciliation.id, { transactionDate: value.transactionDate, description: value.description || null, amount: value.amount, referenceNumber: null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.addLineDialogOpen.set(false);
          this.toastService.success('Statement line added.');
          this.lineForm.reset({ transactionDate: today(), amount: null, description: '' });
          this.addingLine.set(false);
          this.loadReconciliation(reconciliation.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to add statement line.');
          this.addingLine.set(false);
        },
      });
  }

  protected onImportFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.importFile.set(input.files?.item(0) ?? null);
  }

  protected importStatementFile(): void {
    const reconciliation = this.reconciliation();
    const file = this.importFile();

    if (reconciliation === null || file === null) {
      return;
    }

    this.importing.set(true);

    const isExcel = file.name.toLowerCase().endsWith('.xlsx');
    const read = isExcel ? file.arrayBuffer().then(arrayBufferToBase64) : file.text();

    read
      .then((content) => {
        this.reconciliationService.importStatementLines(reconciliation.id, content, isExcel ? 'Excel' : 'CSV', crypto.randomUUID()).subscribe({
          next: (result) => {
            this.toastService.success(`Imported ${result.imported} statement line(s).`);
            this.importFile.set(null);
            this.importing.set(false);
            this.loadReconciliation(reconciliation.id);
          },
          error: (err) => {
            this.toastService.error(err?.error?.detail ?? 'Failed to import statement lines.');
            this.importing.set(false);
          },
        });
      })
      .catch(() => {
        this.toastService.error('Failed to read the selected file.');
        this.importing.set(false);
      });
  }

  // A stable reference for "no selection yet" -- returning a fresh [] literal here would give the
  // p-multiselect binding a new array identity on every change-detection cycle and never settle.
  private static readonly EMPTY_SELECTION: readonly string[] = [];

  protected selectedForLine(lineId: string): readonly string[] {
    return this.pendingMatchSelections()[lineId] ?? BankReconciliationPage.EMPTY_SELECTION;
  }

  protected setSelectionForLine(lineId: string, bankTransactionIds: string[]): void {
    this.pendingMatchSelections.update((selections) => ({ ...selections, [lineId]: bankTransactionIds }));
  }

  protected match(lineId: string): void {
    const reconciliation = this.reconciliation();
    const bankTransactionIds = this.selectedForLine(lineId);

    if (reconciliation === null || bankTransactionIds.length === 0) {
      return;
    }

    this.reconciliationService.match(reconciliation.id, lineId, [...bankTransactionIds], crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Matched.');
        this.pendingMatchSelections.update((selections) =>
          Object.fromEntries(Object.entries(selections).filter(([key]) => key !== lineId)),
        );
        this.loadReconciliation(reconciliation.id);
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to match.'),
    });
  }

  protected unmatch(lineId: string): void {
    const reconciliation = this.reconciliation();

    if (reconciliation === null) {
      return;
    }

    this.reconciliationService.unmatch(reconciliation.id, lineId, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Unmatched.');
        this.loadReconciliation(reconciliation.id);
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to unmatch.'),
    });
  }

  protected async complete(): Promise<void> {
    const reconciliation = this.reconciliation();

    if (reconciliation === null) {
      return;
    }

    if (reconciliation.difference !== 0) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Complete with a difference',
        message: `This reconciliation still has a difference of ${reconciliation.difference.toFixed(2)}. Complete it anyway?`,
        confirmLabel: 'Complete Anyway',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.completing.set(true);

    this.reconciliationService.complete(reconciliation.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Reconciliation completed.');
        this.completing.set(false);
        this.loadReconciliation(reconciliation.id);
        const bankAccountId = this.selectedBankAccountId();
        if (bankAccountId !== null) {
          this.reconciliationService.list(bankAccountId).subscribe((reconciliations) => this.reconciliations.set(reconciliations));
        }
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? 'Failed to complete reconciliation.');
        this.completing.set(false);
      },
    });
  }

  private loadReconciliation(id: string): void {
    this.reconciliationService.get(id).subscribe((reconciliation) => this.reconciliation.set(reconciliation));
  }
}
