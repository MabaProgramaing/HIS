import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  ConfirmDialogService,
  DataTableCellDirective,
  DataTableComponent,
  ToastService,
  localDateKey,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { MultiSelectModule } from 'primeng/multiselect';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { BankAccount } from '../bank-accounts/bank-account.models';
import { BankAccountService } from '../bank-accounts/bank-account.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { BankReconciliation, BankReconciliationSummary, BankStatementLine, UnmatchedBankTransaction } from './bank-reconciliation.models';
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
  providers: [DecimalPipe],
  imports: [
    AppShellLayoutComponent,
    DataTableCellDirective,
    DataTableComponent,
    DecimalPipe,
    DialogModule,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    MultiSelectModule,
    SelectModule,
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
            <form (ngSubmit)="createReconciliation()" class="brec-page__form">
              <pf-dynamic-form [definition]="createDefinition()" [form]="createForm" />
              <div class="brec-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="creating()" [disabled]="!createFormState.valid()" [label]="'bankReconciliations.start' | translate" />
              </div>
            </form>
          </p-dialog>

          <gl-data-table
            [items]="reconciliations()"
            [columns]="sessionColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'bankReconciliations.sessions' | translate"
            [clickableRows]="true"
            (rowClick)="onSelectReconciliation($event)"
          >
            <ng-template glCell="status" let-row>
              <p-tag [severity]="row.status === 'Completed' ? 'success' : 'info'" [value]="('bankReconciliations.status.' + row.status) | translate" />
            </ng-template>
          </gl-data-table>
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
              <form (ngSubmit)="addLine()" class="brec-page__form">
                <pf-dynamic-form [definition]="lineDefinition()" [form]="lineForm" />
                <div class="brec-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="addingLine()" [disabled]="!lineFormState.valid()" [label]="'bankReconciliations.addLine' | translate" />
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

          <gl-data-table
            [items]="reconciliation()!.statementLines"
            [columns]="statementLineColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'bankReconciliations.statementLines' | translate"
            [rowActions]="statementLineRowActions()"
          >
            <ng-template glCell="matchedTransaction" let-line>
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
            </ng-template>
          </gl-data-table>

          <gl-data-table
            [items]="reconciliation()!.unmatchedTransactions"
            [columns]="unmatchedColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'bankReconciliations.outstanding' | translate"
            [description]="'bankReconciliations.outstandingHint' | translate"
          />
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
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);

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

  private static readonly CREATE_FIELDS: readonly FieldDefinition[] = [
    { key: 'statementDate', fieldType: 'date', required: true },
    { key: 'statementEndingBalance', fieldType: 'number', required: true },
  ];

  protected readonly createForm = buildFormGroup({ id: 'bank-reconciliation-create', fields: BankReconciliationPage.CREATE_FIELDS }, { statementDate: today() });
  protected readonly createFormState = trackFormInstanceState(this.createForm);

  protected readonly createDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'bank-reconciliation-create',
      fields: [
        { ...BankReconciliationPage.CREATE_FIELDS[0], label: this.translate.instant('bankReconciliations.statementDate') },
        { ...BankReconciliationPage.CREATE_FIELDS[1], label: this.translate.instant('bankReconciliations.statementEndingBalance'), props: { step: 0.01 } },
      ],
    };
  });

  private static readonly LINE_FIELDS: readonly FieldDefinition[] = [
    { key: 'transactionDate', fieldType: 'date', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(-1000000000), Validators.max(1000000000)] },
    { key: 'description', fieldType: 'text' },
  ];

  protected readonly lineForm = buildFormGroup({ id: 'bank-reconciliation-line', fields: BankReconciliationPage.LINE_FIELDS }, { transactionDate: today() });
  protected readonly lineFormState = trackFormInstanceState(this.lineForm);

  protected readonly lineDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'bank-reconciliation-line',
      fields: [
        { ...BankReconciliationPage.LINE_FIELDS[0], label: this.translate.instant('common.date') },
        { ...BankReconciliationPage.LINE_FIELDS[1], label: this.translate.instant('bankReconciliations.amountSigned'), props: { step: 0.01 } },
        { ...BankReconciliationPage.LINE_FIELDS[2], label: this.translate.instant('common.description') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.bankAccountService.list(true).subscribe((bankAccounts) => this.bankAccounts.set(bankAccounts));
  }

  protected bankAccountLabel(bankAccount: BankAccount | undefined): string {
    return bankAccount ? `${bankAccount.code} -- ${bankAccount.name}` : '';
  }

  protected readonly sessionColumns = computed<DataTableColumn<BankReconciliationSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'statementDate', header: this.translate.instant('bankReconciliations.statementDate'), alwaysVisible: true, cell: (row) => row.statementDate },
      { key: 'endingBalance', header: this.translate.instant('bankReconciliations.endingBalance'), cell: (row) => this.decimalPipe.transform(row.statementEndingBalance, '1.2-2') ?? '' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly statementLineColumns = computed<DataTableColumn<BankStatementLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'date', header: this.translate.instant('common.date'), alwaysVisible: true, cell: (row) => row.transactionDate },
      { key: 'description', header: this.translate.instant('common.description'), cell: (row) => row.description || '—' },
      { key: 'amount', header: this.translate.instant('common.amount'), cell: (row) => this.decimalPipe.transform(row.amount, '1.2-2') ?? '' },
      { key: 'matchedTransaction', header: this.translate.instant('bankReconciliations.matchedTransaction'), exportable: false },
    ];
  });

  protected readonly statementLineRowActions = computed<DataTableRowAction<BankStatementLine>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-times',
        label: this.translate.instant('bankReconciliations.unmatch'),
        severity: 'secondary',
        visible: (row) => row.matches.length > 0 && this.reconciliation()?.status === 'InProgress',
        onClick: (row) => this.unmatch(row.id),
      },
    ];
  });

  protected readonly unmatchedColumns = computed<DataTableColumn<UnmatchedBankTransaction>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('bankReconciliations.number'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'date', header: this.translate.instant('common.date'), cell: (row) => row.transactionDate },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.translate.instant('bankAccounts.txType.' + row.type) },
      { key: 'amount', header: this.translate.instant('common.amount'), cell: (row) => this.decimalPipe.transform(row.amount, '1.2-2') ?? '' },
    ];
  });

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

  protected onSelectReconciliation(summary: BankReconciliationSummary): void {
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
