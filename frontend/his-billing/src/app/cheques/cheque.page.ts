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
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { BankAccount } from '../bank-accounts/bank-account.models';
import { BankAccountService } from '../bank-accounts/bank-account.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Cheque } from './cheque.models';
import { ChequeService } from './cheque.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-cheque-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="chq-page">
        <p class="chq-page__subtitle" [innerHTML]="'cheques.subtitle' | translate"></p>

        <div class="chq-page__issue-forms">
          <p-dialog [header]="'cheques.issueOutgoing' | translate" [modal]="true" [(visible)]="issueOutgoingDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form (ngSubmit)="issueOutgoing()" class="chq-page__form">
              <pf-dynamic-form [definition]="outgoingDefinition()" [form]="outgoingForm" />
              <div class="chq-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="issuing()" [disabled]="!outgoingFormState.valid()" [label]="'cheques.issueCheque' | translate" />
              </div>
            </form>
          </p-dialog>

          <p-dialog [header]="'cheques.recordIncoming' | translate" [modal]="true" [(visible)]="recordIncomingDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="chq-page__subtitle">{{ 'cheques.incomingHint' | translate }}</p>
            <form (ngSubmit)="recordIncoming()" class="chq-page__form">
              <pf-dynamic-form [definition]="incomingDefinition()" [form]="incomingForm" />
              <div class="chq-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="recording()" [disabled]="!incomingFormState.valid()" [label]="'cheques.recordCheque' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>
        </div>

        <gl-data-table
          [items]="cheques()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'cheques.title' | translate"
          [rowActions]="rowActions()"
        >
          <p-button toolbar-actions [label]="'cheques.issueOutgoing' | translate" icon="pi pi-plus" (onClick)="issueOutgoingDialogOpen.set(true)" />
          <p-button toolbar-actions [label]="'cheques.recordIncoming' | translate" icon="pi pi-plus" (onClick)="recordIncomingDialogOpen.set(true)" />
          <ng-template glCell="direction" let-cheque>
            <p-tag [severity]="cheque.direction === 'Incoming' ? 'success' : 'info'" [value]="('cheques.direction.' + cheque.direction) | translate" />
          </ng-template>
          <ng-template glCell="status" let-cheque>
            <p-tag [severity]="statusSeverity(cheque.status)" [value]="('cheques.status.' + cheque.status) | translate" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './cheque.page.scss',
})
export class ChequePage {
  private readonly chequeService = inject(ChequeService);
  private readonly bankAccountService = inject(BankAccountService);
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);

  protected readonly issueOutgoingDialogOpen = signal(false);
  protected readonly recordIncomingDialogOpen = signal(false);
  protected readonly cheques = signal<Cheque[]>([]);
  protected readonly bankAccounts = signal<BankAccount[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly loading = signal(false);
  protected readonly issuing = signal(false);
  protected readonly recording = signal(false);

  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));
  protected readonly bankAccountOptions = computed<readonly FieldOption[]>(() => this.bankAccounts().map((b) => ({ id: b.id, label: this.bankAccountLabel(b) })));
  protected readonly postingAccountOptions = computed<readonly FieldOption[]>(() => this.postingAccounts().map((a) => ({ id: a.id, label: this.accountLabel(a) })));
  protected readonly fiscalPeriodOptions = computed<readonly FieldOption[]>(() => this.fiscalPeriods().map((p) => ({ id: p.id, label: p.name })));

  protected readonly columns = computed<DataTableColumn<Cheque>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'chequeNo', header: this.translate.instant('cheques.columns.chequeNo'), alwaysVisible: true, cell: (row) => row.chequeNumber },
      { key: 'direction', header: this.translate.instant('cheques.columns.direction'), exportable: false },
      { key: 'bankAccount', header: this.translate.instant('cheques.form.bankAccount'), cell: (row) => row.bankAccountCode },
      { key: 'counterparty', header: this.translate.instant('cheques.columns.counterparty'), cell: (row) => row.counterpartyName },
      { key: 'amount', header: this.translate.instant('common.amount'), cell: (row) => row.amount.toFixed(2) },
      { key: 'issueDate', header: this.translate.instant('cheques.form.issueDate'), cell: (row) => row.issueDate },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<Cheque>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-inbox',
        label: this.translate.instant('cheques.actions.deposit'),
        visible: (row) => row.direction === 'Incoming' && row.status === 'Recorded',
        onClick: (row) => this.deposit(row),
      },
      {
        icon: 'pi pi-check',
        label: this.translate.instant('cheques.actions.clear'),
        visible: (row) => row.status === 'Recorded' || row.status === 'Deposited',
        onClick: (row) => this.clear(row),
      },
      {
        icon: 'pi pi-exclamation-triangle',
        label: this.translate.instant('cheques.actions.bounce'),
        severity: 'danger',
        visible: (row) => row.status === 'Recorded' || row.status === 'Deposited',
        onClick: (row) => this.bounce(row),
      },
      {
        icon: 'pi pi-times',
        label: this.translate.instant('common.cancel'),
        severity: 'danger',
        visible: (row) => row.status === 'Recorded',
        onClick: (row) => this.cancel(row),
      },
    ];
  });

  private static readonly OUTGOING_FIELDS: readonly FieldDefinition[] = [
    { key: 'chequeNumber', fieldType: 'text', required: true },
    { key: 'bankAccountId', fieldType: 'select', required: true },
    { key: 'payeeName', fieldType: 'text', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'issueDate', fieldType: 'date', required: true },
    { key: 'dueDate', fieldType: 'date' },
    { key: 'fiscalPeriodId', fieldType: 'select', required: true },
    { key: 'offsetAccountId', fieldType: 'select', required: true },
  ];

  protected readonly outgoingForm = buildFormGroup({ id: 'cheque-outgoing', fields: ChequePage.OUTGOING_FIELDS }, { issueDate: today() });
  protected readonly outgoingFormState = trackFormInstanceState(this.outgoingForm);

  protected readonly outgoingDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'cheque-outgoing',
      fields: [
        { ...ChequePage.OUTGOING_FIELDS[0], label: this.translate.instant('cheques.form.chequeNumber') },
        { ...ChequePage.OUTGOING_FIELDS[1], label: this.translate.instant('cheques.form.bankAccount'), props: { options: this.bankAccountOptions(), placeholder: this.translate.instant('cheques.form.selectBankAccount') } },
        { ...ChequePage.OUTGOING_FIELDS[2], label: this.translate.instant('cheques.form.payee') },
        { ...ChequePage.OUTGOING_FIELDS[3], label: this.translate.instant('common.amount'), props: { min: 0.01, step: 0.01 } },
        { ...ChequePage.OUTGOING_FIELDS[4], label: this.translate.instant('cheques.form.issueDate') },
        { ...ChequePage.OUTGOING_FIELDS[5], label: this.translate.instant('cheques.form.dueDatePostDated') },
        { ...ChequePage.OUTGOING_FIELDS[6], label: this.translate.instant('cheques.form.fiscalPeriod'), props: { options: this.fiscalPeriodOptions(), placeholder: this.translate.instant('cheques.form.selectPeriod') } },
        { ...ChequePage.OUTGOING_FIELDS[7], label: this.translate.instant('cheques.form.offsetPayable'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('cheques.form.selectAccount') } },
      ],
    };
  });

  private static readonly INCOMING_FIELDS: readonly FieldDefinition[] = [
    { key: 'chequeNumber', fieldType: 'text', required: true },
    { key: 'bankAccountId', fieldType: 'select', required: true },
    { key: 'payerName', fieldType: 'text', required: true },
    { key: 'amount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'receivedDate', fieldType: 'date', required: true },
    { key: 'dueDate', fieldType: 'date' },
    { key: 'offsetAccountId', fieldType: 'select', required: true },
  ];

  protected readonly incomingForm = buildFormGroup({ id: 'cheque-incoming', fields: ChequePage.INCOMING_FIELDS }, { receivedDate: today() });
  protected readonly incomingFormState = trackFormInstanceState(this.incomingForm);

  protected readonly incomingDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'cheque-incoming',
      fields: [
        { ...ChequePage.INCOMING_FIELDS[0], label: this.translate.instant('cheques.form.chequeNumber') },
        { ...ChequePage.INCOMING_FIELDS[1], label: this.translate.instant('cheques.form.bankAccount'), props: { options: this.bankAccountOptions(), placeholder: this.translate.instant('cheques.form.selectBankAccount') } },
        { ...ChequePage.INCOMING_FIELDS[2], label: this.translate.instant('cheques.form.payer') },
        { ...ChequePage.INCOMING_FIELDS[3], label: this.translate.instant('common.amount'), props: { min: 0.01, step: 0.01 } },
        { ...ChequePage.INCOMING_FIELDS[4], label: this.translate.instant('cheques.form.receivedDate') },
        { ...ChequePage.INCOMING_FIELDS[5], label: this.translate.instant('cheques.form.dueDatePostDated') },
        { ...ChequePage.INCOMING_FIELDS[6], label: this.translate.instant('cheques.form.offsetReceivable'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('cheques.form.selectAccount') } },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.loadCheques();
    this.bankAccountService.list(false).subscribe((bankAccounts) => this.bankAccounts.set(bankAccounts));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  protected bankAccountLabel(bankAccount: BankAccount | undefined): string {
    return bankAccount ? `${bankAccount.code} -- ${bankAccount.name}` : '';
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected statusSeverity(status: Cheque['status']): 'success' | 'danger' | 'info' | 'secondary' {
    if (status === 'Cleared') return 'success';
    if (status === 'Bounced' || status === 'Cancelled') return 'danger';
    if (status === 'Deposited') return 'info';
    return 'secondary';
  }

  protected issueOutgoing(): void {
    if (this.outgoingForm.invalid) {
      return;
    }

    const value = this.outgoingForm.getRawValue();

    if (value.bankAccountId === null || value.amount === null || value.fiscalPeriodId === null || value.offsetAccountId === null) {
      return;
    }

    this.issuing.set(true);

    this.chequeService
      .issueOutgoing(
        {
          chequeNumber: value.chequeNumber,
          bankAccountId: value.bankAccountId,
          payeeName: value.payeeName,
          amount: value.amount,
          issueDate: value.issueDate,
          dueDate: value.dueDate || null,
          fiscalPeriodId: value.fiscalPeriodId,
          offsetAccountId: value.offsetAccountId,
          description: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.issueOutgoingDialogOpen.set(false);
          this.toastService.success(this.translate.instant('cheques.toast.issued'));
          this.outgoingForm.reset({ chequeNumber: '', bankAccountId: null, payeeName: '', amount: null, issueDate: today(), dueDate: '', fiscalPeriodId: null, offsetAccountId: null });
          this.issuing.set(false);
          this.loadCheques();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('cheques.toast.issueFailed'));
          this.issuing.set(false);
        },
      });
  }

  protected recordIncoming(): void {
    if (this.incomingForm.invalid) {
      return;
    }

    const value = this.incomingForm.getRawValue();

    if (value.bankAccountId === null || value.amount === null || value.offsetAccountId === null) {
      return;
    }

    this.recording.set(true);

    this.chequeService
      .recordIncoming(
        {
          chequeNumber: value.chequeNumber,
          bankAccountId: value.bankAccountId,
          payerName: value.payerName,
          amount: value.amount,
          receivedDate: value.receivedDate,
          dueDate: value.dueDate || null,
          offsetAccountId: value.offsetAccountId,
          description: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.recordIncomingDialogOpen.set(false);
          this.toastService.success(this.translate.instant('cheques.toast.recorded'));
          this.incomingForm.reset({ chequeNumber: '', bankAccountId: null, payerName: '', amount: null, receivedDate: today(), dueDate: '', offsetAccountId: null });
          this.recording.set(false);
          this.loadCheques();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('cheques.toast.recordFailed'));
          this.recording.set(false);
        },
      });
  }

  protected deposit(cheque: Cheque): void {
    const fiscalPeriodId = this.fiscalPeriods()[0]?.id;

    if (!fiscalPeriodId) {
      this.toastService.error(this.translate.instant('cheques.toast.noFiscalPeriod'));
      return;
    }

    this.chequeService.deposit(cheque.id, { fiscalPeriodId, depositDate: today() }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cheques.toast.deposited'));
        this.loadCheques();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('cheques.toast.depositFailed')),
    });
  }

  protected clear(cheque: Cheque): void {
    this.chequeService.clear(cheque.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cheques.toast.cleared'));
        this.loadCheques();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('cheques.toast.clearFailed')),
    });
  }

  protected async bounce(cheque: Cheque): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('cheques.confirmBounce.title'),
      message: this.translate.instant('cheques.confirmBounce.message', { number: cheque.chequeNumber }),
      confirmLabel: this.translate.instant('cheques.confirmBounce.confirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    const fiscalPeriodId = this.fiscalPeriods()[0]?.id;

    if (!fiscalPeriodId) {
      this.toastService.error(this.translate.instant('cheques.toast.noFiscalPeriod'));
      return;
    }

    this.chequeService.bounce(cheque.id, { fiscalPeriodId, bounceDate: today(), description: null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cheques.toast.bounced'));
        this.loadCheques();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('cheques.toast.bounceFailed')),
    });
  }

  protected async cancel(cheque: Cheque): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('cheques.confirmCancel.title'),
      message: this.translate.instant(cheque.journalEntryId ? 'cheques.confirmCancel.messagePosted' : 'cheques.confirmCancel.messageUnposted', { number: cheque.chequeNumber }),
      confirmLabel: this.translate.instant('cheques.confirmCancel.confirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    const fiscalPeriodId = this.fiscalPeriods()[0]?.id ?? null;

    this.chequeService.cancel(cheque.id, { fiscalPeriodId, cancelDate: fiscalPeriodId ? today() : null, description: null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cheques.toast.cancelled'));
        this.loadCheques();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('cheques.toast.cancelFailed')),
    });
  }

  private loadCheques(): void {
    this.loading.set(true);

    this.chequeService.list().subscribe({
      next: (cheques) => {
        this.cheques.set(cheques);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('cheques.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
