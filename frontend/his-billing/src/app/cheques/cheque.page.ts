import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="chq-page">
        <header class="chq-page__header">
          <div>
            <h1>{{ 'cheques.title' | translate }}</h1>
            <p class="chq-page__subtitle" [innerHTML]="'cheques.subtitle' | translate"></p>
          </div>
        </header>

        <div class="chq-page__issue-forms">
          <div class="billing-actions-row">
            <p-button [label]="'cheques.issueOutgoing' | translate" icon="pi pi-plus" (onClick)="issueOutgoingDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'cheques.issueOutgoing' | translate" [modal]="true" [(visible)]="issueOutgoingDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="outgoingForm" (ngSubmit)="issueOutgoing()" class="chq-page__form">
              <label class="chq-page__field">
                {{ 'cheques.form.chequeNumber' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="chequeNumber" />
              </label>
              <label class="chq-page__field">
                {{ 'cheques.form.bankAccount' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <p-select formControlName="bankAccountId" [options]="bankAccounts()" optionLabel="code" optionValue="id" [placeholder]="'cheques.form.selectBankAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ bankAccountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ bankAccountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="chq-page__field">
                {{ 'cheques.form.payee' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="payeeName" />
              </label>
              <label class="chq-page__field">
                {{ 'common.amount' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
              </label>
              <label class="chq-page__field">
                {{ 'cheques.form.issueDate' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="issueDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="chq-page__field">
                {{ 'cheques.form.dueDatePostDated' | translate }}
                <input pInputText formControlName="dueDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="chq-page__field">
                {{ 'cheques.form.fiscalPeriod' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'cheques.form.selectPeriod' | translate" />
              </label>
              <label class="chq-page__field">
                {{ 'cheques.form.offsetPayable' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <p-select formControlName="offsetAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'cheques.form.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <div class="chq-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="issuing()" [disabled]="outgoingForm.invalid" [label]="'cheques.issueCheque' | translate" />
              </div>
            </form>
          </p-dialog>

          <div class="billing-actions-row">
            <p-button [label]="'cheques.recordIncoming' | translate" icon="pi pi-plus" (onClick)="recordIncomingDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'cheques.recordIncoming' | translate" [modal]="true" [(visible)]="recordIncomingDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="chq-page__subtitle">{{ 'cheques.incomingHint' | translate }}</p>
            <form [formGroup]="incomingForm" (ngSubmit)="recordIncoming()" class="chq-page__form">
              <label class="chq-page__field">
                {{ 'cheques.form.chequeNumber' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="chequeNumber" />
              </label>
              <label class="chq-page__field">
                {{ 'cheques.form.bankAccount' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <p-select formControlName="bankAccountId" [options]="bankAccounts()" optionLabel="code" optionValue="id" [placeholder]="'cheques.form.selectBankAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ bankAccountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ bankAccountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="chq-page__field">
                {{ 'cheques.form.payer' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="payerName" />
              </label>
              <label class="chq-page__field">
                {{ 'common.amount' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0.01" step="0.01" formControlName="amount" />
              </label>
              <label class="chq-page__field">
                {{ 'cheques.form.receivedDate' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="receivedDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="chq-page__field">
                {{ 'cheques.form.dueDatePostDated' | translate }}
                <input pInputText formControlName="dueDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="chq-page__field">
                {{ 'cheques.form.offsetReceivable' | translate }} <span class="chq-page__required" aria-hidden="true">*</span>
                <p-select formControlName="offsetAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'cheques.form.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <div class="chq-page__form-actions">
                <span></span>
                <p-button type="submit" [loading]="recording()" [disabled]="incomingForm.invalid" [label]="'cheques.recordCheque' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>
        </div>

        <p-card [header]="'cheques.title' | translate">
          @if (cheques().length === 0) {
            <div class="chq-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-file" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'cheques.empty.title' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'cheques.empty.subtitle' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="cheques()" [loading]="loading()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'cheques.columns.chequeNo' | translate }}</th>
                  <th>{{ 'cheques.columns.direction' | translate }}</th>
                  <th>{{ 'cheques.form.bankAccount' | translate }}</th>
                  <th>{{ 'cheques.columns.counterparty' | translate }}</th>
                  <th class="chq-page__amount-col">{{ 'common.amount' | translate }}</th>
                  <th>{{ 'cheques.form.issueDate' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-cheque>
                <tr>
                  <td class="chq-page__code">{{ cheque.chequeNumber }}</td>
                  <td><p-tag [severity]="cheque.direction === 'Incoming' ? 'success' : 'info'" [value]="('cheques.direction.' + cheque.direction) | translate" /></td>
                  <td>{{ cheque.bankAccountCode }}</td>
                  <td>{{ cheque.counterpartyName }}</td>
                  <td class="chq-page__amount-col">{{ cheque.amount | number: '1.2-2' }}</td>
                  <td>{{ cheque.issueDate }}</td>
                  <td><p-tag [severity]="statusSeverity(cheque.status)" [value]="('cheques.status.' + cheque.status) | translate" /></td>
                  <td class="chq-page__actions">
                    @if (cheque.direction === 'Incoming' && cheque.status === 'Recorded') {
                      <p-button severity="secondary" [text]="true" [label]="'cheques.actions.deposit' | translate" (onClick)="deposit(cheque)" />
                    }
                    @if (cheque.status === 'Recorded' || cheque.status === 'Deposited') {
                      <p-button severity="secondary" [text]="true" [label]="'cheques.actions.clear' | translate" (onClick)="clear(cheque)" />
                      <p-button severity="danger" [text]="true" [label]="'cheques.actions.bounce' | translate" (onClick)="bounce(cheque)" />
                    }
                    @if (cheque.status === 'Recorded') {
                      <p-button severity="danger" [text]="true" [label]="'common.cancel' | translate" (onClick)="cancel(cheque)" />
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
  styleUrl: './cheque.page.scss',
})
export class ChequePage {
  private readonly chequeService = inject(ChequeService);
  private readonly bankAccountService = inject(BankAccountService);
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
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

  protected readonly outgoingForm = this.formBuilder.nonNullable.group({
    chequeNumber: ['', Validators.required],
    bankAccountId: [null as string | null, Validators.required],
    payeeName: ['', Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    issueDate: [today(), Validators.required],
    dueDate: [''],
    fiscalPeriodId: [null as string | null, Validators.required],
    offsetAccountId: [null as string | null, Validators.required],
  });

  protected readonly incomingForm = this.formBuilder.nonNullable.group({
    chequeNumber: ['', Validators.required],
    bankAccountId: [null as string | null, Validators.required],
    payerName: ['', Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    receivedDate: [today(), Validators.required],
    dueDate: [''],
    offsetAccountId: [null as string | null, Validators.required],
  });

  constructor() {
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
