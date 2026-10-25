import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  return localDateKey();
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
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="brec-page">
        <header class="brec-page__header">
          <div>
            <h1>{{ 'bankReconciliations.title' | translate }}</h1>
            <p class="brec-page__subtitle" [innerHTML]="'bankReconciliations.subtitle' | translate"></p>
          </div>
        </header>

        <p-card [header]="'bankReconciliations.selectBankAccount' | translate">
          <label class="brec-page__field">
            {{ 'bankReconciliations.bankAccount' | translate }}
            <p-select [options]="bankAccounts()" optionLabel="code" optionValue="id" [placeholder]="'bankReconciliations.selectBankAccountPlaceholder' | translate" [ngModel]="selectedBankAccountId()" (ngModelChange)="onSelectBankAccount($event)" [ngModelOptions]="{ standalone: true }">
              <ng-template #selectedItem let-selected>{{ bankAccountLabel(selected) }}</ng-template>
              <ng-template #item let-option>{{ bankAccountLabel(option) }}</ng-template>
            </p-select>
          </label>
        </p-card>

        @if (selectedBankAccountId() !== null) {
          <div class="billing-actions-row">
            <p-button [label]="'bankReconciliations.newReconciliation' | translate" icon="pi pi-plus" (onClick)="createReconciliationDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'bankReconciliations.newReconciliation' | translate" [modal]="true" [(visible)]="createReconciliationDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="createForm" (ngSubmit)="createReconciliation()" class="brec-page__form">
              <div class="brec-page__row">
                <label class="brec-page__field">
                  {{ 'bankReconciliations.statementDate' | translate }} <span class="brec-page__required" aria-hidden="true">*</span>
                  <input pInputText formControlName="statementDate" placeholder="YYYY-MM-DD" />
                </label>
                <label class="brec-page__field">
                  {{ 'bankReconciliations.statementEndingBalance' | translate }} <span class="brec-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" step="0.01" formControlName="statementEndingBalance" />
                </label>
              </div>
              <div class="brec-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="creating()" [disabled]="createForm.invalid" [label]="'bankReconciliations.start' | translate" />
              </div>
            </form>
          </p-dialog>

          <p-card [header]="'bankReconciliations.sessions' | translate">
            @if (reconciliations().length === 0) {
              <div class="brec-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'bankReconciliations.emptySessions.title' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'bankReconciliations.emptySessions.subtitle' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="reconciliations()" dataKey="id" styleClass="billing-table" selectionMode="single" [(selection)]="selectedSummary" (onRowSelect)="onSelectReconciliation($event.data)">
                <ng-template #header>
                  <tr>
                    <th>{{ 'bankReconciliations.statementDate' | translate }}</th>
                    <th>{{ 'bankReconciliations.endingBalance' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr [pSelectableRow]="row">
                    <td>{{ row.statementDate }}</td>
                    <td>{{ row.statementEndingBalance | number: '1.2-2' }}</td>
                    <td><p-tag [severity]="row.status === 'Completed' ? 'success' : 'info'" [value]="('bankReconciliations.status.' + row.status) | translate" /></td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        }

        @if (reconciliation() !== null) {
          <p-card [header]="'bankReconciliations.balancesFor' | translate: { date: reconciliation()!.statementDate }">
            <div class="brec-page__balances">
              <div class="brec-page__balance-card">
                <span class="brec-page__balance-label">{{ 'bankReconciliations.bookBalance' | translate }}</span>
                <span class="brec-page__balance-value">{{ reconciliation()!.bookBalance | number: '1.2-2' }}</span>
              </div>
              <div class="brec-page__balance-card">
                <span class="brec-page__balance-label">{{ 'bankReconciliations.statementEndingBalance' | translate }}</span>
                <span class="brec-page__balance-value">{{ reconciliation()!.statementEndingBalance | number: '1.2-2' }}</span>
              </div>
              <div class="brec-page__balance-card">
                <span class="brec-page__balance-label">{{ 'bankReconciliations.adjustedBankBalance' | translate }}</span>
                <span class="brec-page__balance-value">{{ reconciliation()!.adjustedBankBalance | number: '1.2-2' }}</span>
              </div>
              <div class="brec-page__balance-card" [class.brec-page__balance-card--off]="reconciliation()!.difference !== 0">
                <span class="brec-page__balance-label">{{ 'bankReconciliations.difference' | translate }}</span>
                <span class="brec-page__balance-value">{{ reconciliation()!.difference | number: '1.2-2' }}</span>
              </div>
            </div>
            @if (reconciliation()!.status === 'InProgress') {
              <div class="brec-page__form-actions">
                <span></span>
                <p-button [loading]="completing()" [label]="'bankReconciliations.markComplete' | translate" severity="secondary" (onClick)="complete()" />
              </div>
            }
          </p-card>

          @if (reconciliation()!.status === 'InProgress') {
            <div class="billing-actions-row">
              <p-button [label]="'bankReconciliations.addStatementLine' | translate" icon="pi pi-plus" (onClick)="addLineDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'bankReconciliations.addStatementLine' | translate" [modal]="true" [(visible)]="addLineDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="brec-page__subtitle">{{ 'bankReconciliations.addStatementLineHint' | translate }}</p>
              <form [formGroup]="lineForm" (ngSubmit)="addLine()" class="brec-page__form">
                <div class="brec-page__row">
                  <label class="brec-page__field">
                    {{ 'common.date' | translate }} <span class="brec-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="transactionDate" placeholder="YYYY-MM-DD" />
                  </label>
                  <label class="brec-page__field">
                    {{ 'bankReconciliations.amountSigned' | translate }} <span class="brec-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" step="0.01" formControlName="amount" />
                  </label>
                  <label class="brec-page__field">
                    {{ 'common.description' | translate }}
                    <input pInputText formControlName="description" />
                  </label>
                </div>
                <div class="brec-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="addingLine()" [disabled]="lineForm.invalid" [label]="'bankReconciliations.addLine' | translate" />
                </div>
              </form>
            </p-dialog>
          }

          @if (reconciliation()!.status === 'InProgress') {
            <p-card [header]="'bankReconciliations.importLines' | translate">
              <p class="brec-page__subtitle" [innerHTML]="'bankReconciliations.importHint' | translate"></p>
              <div class="brec-page__form-actions">
                <input type="file" accept=".csv,text/csv,.xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" (change)="onImportFileSelected($event)" />
                <p-button [loading]="importing()" [disabled]="importFile() === null" [label]="'bankReconciliations.import' | translate" severity="secondary" (onClick)="importStatementFile()" />
              </div>
            </p-card>
          }

          <p-card [header]="'bankReconciliations.statementLines' | translate">
            @if (reconciliation()!.statementLines.length === 0) {
              <div class="brec-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-file" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'bankReconciliations.emptyLines.title' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'bankReconciliations.emptyLines.subtitle' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="reconciliation()!.statementLines" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.date' | translate }}</th>
                    <th>{{ 'common.description' | translate }}</th>
                    <th class="brec-page__amount-col">{{ 'common.amount' | translate }}</th>
                    <th>{{ 'bankReconciliations.matchedTransaction' | translate }}</th>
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
                            <p-tag severity="success" [value]="m.number + ' (' + (('bankAccounts.txType.' + m.type) | translate) + ')'" />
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
                            [placeholder]="'bankReconciliations.selectToMatch' | translate"
                            [ngModel]="selectedForLine(line.id)"
                            (ngModelChange)="setSelectionForLine(line.id, $event)"
                            [ngModelOptions]="{ standalone: true }"
                          >
                            <ng-template #item let-option>{{ option.number }} -- {{ ('bankAccounts.txType.' + option.type) | translate }} ({{ option.amount | number: '1.2-2' }})</ng-template>
                          </p-multiselect>
                          <p-button [text]="true" [label]="'bankReconciliations.match' | translate" [disabled]="selectedForLine(line.id).length === 0" (onClick)="match(line.id)" />
                        </div>
                      } @else {
                        <span>—</span>
                      }
                    </td>
                    <td>
                      @if (line.matches.length > 0 && reconciliation()!.status === 'InProgress') {
                        <p-button severity="secondary" [text]="true" [label]="'bankReconciliations.unmatch' | translate" (onClick)="unmatch(line.id)" />
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>

          <p-card [header]="'bankReconciliations.outstanding' | translate">
            <p class="brec-page__subtitle">{{ 'bankReconciliations.outstandingHint' | translate }}</p>
            @if (reconciliation()!.unmatchedTransactions.length === 0) {
              <div class="brec-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-check" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'bankReconciliations.nothingOutstanding' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="reconciliation()!.unmatchedTransactions" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'bankReconciliations.number' | translate }}</th>
                    <th>{{ 'common.date' | translate }}</th>
                    <th>{{ 'common.type' | translate }}</th>
                    <th class="brec-page__amount-col">{{ 'common.amount' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-tx>
                  <tr>
                    <td class="brec-page__code">{{ tx.number }}</td>
                    <td>{{ tx.transactionDate }}</td>
                    <td>{{ ('bankAccounts.txType.' + tx.type) | translate }}</td>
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
  private readonly translate = inject(TranslateService);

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
          this.toastService.success(this.translate.instant('bankReconciliations.toast.started'));
          this.createForm.reset({ statementDate: today(), statementEndingBalance: null });
          this.creating.set(false);
          this.reconciliationService.list(bankAccountId).subscribe((reconciliations) => this.reconciliations.set(reconciliations));
          this.loadReconciliation(created.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('bankReconciliations.toast.startFailed'));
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
          this.toastService.success(this.translate.instant('bankReconciliations.toast.lineAdded'));
          this.lineForm.reset({ transactionDate: today(), amount: null, description: '' });
          this.addingLine.set(false);
          this.loadReconciliation(reconciliation.id);
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('bankReconciliations.toast.addLineFailed'));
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
            this.toastService.success(this.translate.instant('bankReconciliations.toast.imported', { count: result.imported }));
            this.importFile.set(null);
            this.importing.set(false);
            this.loadReconciliation(reconciliation.id);
          },
          error: (err) => {
            this.toastService.error(err?.error?.detail ?? this.translate.instant('bankReconciliations.toast.importFailed'));
            this.importing.set(false);
          },
        });
      })
      .catch(() => {
        this.toastService.error(this.translate.instant('bankReconciliations.toast.readFileFailed'));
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
        this.toastService.success(this.translate.instant('bankReconciliations.toast.matched'));
        this.pendingMatchSelections.update((selections) =>
          Object.fromEntries(Object.entries(selections).filter(([key]) => key !== lineId)),
        );
        this.loadReconciliation(reconciliation.id);
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('bankReconciliations.toast.matchFailed')),
    });
  }

  protected unmatch(lineId: string): void {
    const reconciliation = this.reconciliation();

    if (reconciliation === null) {
      return;
    }

    this.reconciliationService.unmatch(reconciliation.id, lineId, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('bankReconciliations.toast.unmatched'));
        this.loadReconciliation(reconciliation.id);
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('bankReconciliations.toast.unmatchFailed')),
    });
  }

  protected async complete(): Promise<void> {
    const reconciliation = this.reconciliation();

    if (reconciliation === null) {
      return;
    }

    if (reconciliation.difference !== 0) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('bankReconciliations.confirmComplete.title'),
        message: this.translate.instant('bankReconciliations.confirmComplete.message', { difference: reconciliation.difference.toFixed(2) }),
        confirmLabel: this.translate.instant('bankReconciliations.confirmComplete.confirm'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.completing.set(true);

    this.reconciliationService.complete(reconciliation.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('bankReconciliations.toast.completed'));
        this.completing.set(false);
        this.loadReconciliation(reconciliation.id);
        const bankAccountId = this.selectedBankAccountId();
        if (bankAccountId !== null) {
          this.reconciliationService.list(bankAccountId).subscribe((reconciliations) => this.reconciliations.set(reconciliations));
        }
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('bankReconciliations.toast.completeFailed'));
        this.completing.set(false);
      },
    });
  }

  private loadReconciliation(id: string): void {
    this.reconciliationService.get(id).subscribe((reconciliation) => this.reconciliation.set(reconciliation));
  }
}
