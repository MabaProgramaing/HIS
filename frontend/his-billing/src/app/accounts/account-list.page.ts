import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Subject, debounceTime } from 'rxjs';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ACCOUNT_TYPES, CASH_FLOW_CATEGORIES, Account, AccountType, CashFlowCategory } from './account.models';
import { AccountService } from './account.service';

@Component({
  selector: 'his-billing-account-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DialogModule,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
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

      <div class="account-page">
        <header class="account-page__header">
          <div>
            <h1>Chart of Accounts</h1>
            <p class="account-page__subtitle">The General Ledger's account hierarchy -- every posting must land on a posting account here.</p>
          </div>
          <p-button label="New Account" icon="pi pi-plus" (onClick)="saveAccountDialogOpen.set(true)" />
        </header>

        <div class="account-page__grid">
          <p-dialog header="New Account" [modal]="true" [(visible)]="saveAccountDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="account-page__hint">Header accounts (e.g. "Current Assets") group child accounts for reporting and cannot receive postings directly.</p>
            <form [formGroup]="accountForm" (ngSubmit)="saveAccount()" class="account-page__form">
              <label class="account-page__field">
                Code <span class="account-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="account-page__field">
                Name <span class="account-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="account-page__field">
                Type <span class="account-page__required" aria-hidden="true">*</span>
                <p-select formControlName="type" [options]="accountTypes" placeholder="Select type..." />
              </label>
              <label class="account-page__field">
                Parent Account
                <p-select
                  formControlName="parentAccountId"
                  [options]="parentOptions()"
                  optionLabel="label"
                  optionValue="id"
                  [showClear]="true"
                  placeholder="None (top-level)"
                />
              </label>
              <label class="account-page__checkbox">
                <p-checkbox formControlName="isPostingAccount" [binary]="true" inputId="account-posting" />
                Posting account (can receive journal lines)
              </label>
              <label class="account-page__checkbox">
                <p-checkbox formControlName="isCashAccount" [binary]="true" inputId="account-cash" />
                Cash / bank account (for the Cash Flow Statement)
              </label>
              @if (!accountForm.value.isCashAccount) {
                <label class="account-page__field">
                  Cash Flow Category
                  <p-select formControlName="cashFlowCategory" [options]="cashFlowCategories" [showClear]="true" placeholder="Uncategorized" />
                </label>
              }
              <div class="account-page__form-actions">
                <p-button type="submit" [loading]="creatingAccount()" [disabled]="accountForm.invalid" label="Add Account" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="account-page__card-header">
                <span class="account-page__card-title">Accounts</span>
                <label class="account-page__toggle" for="account-show-inactive">
                  <p-checkbox
                    inputId="account-show-inactive"
                    [ngModel]="showInactive()"
                    (ngModelChange)="toggleShowInactive()"
                    [binary]="true"
                  />
                  Show inactive
                </label>
              </div>
            </ng-template>

            <p-iconfield class="account-page__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                placeholder="Search accounts..."
                [ngModel]="search()"
                (ngModelChange)="onSearchChange($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </p-iconfield>

            @if (accounts().length === 0) {
              <div class="account-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-sitemap" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No accounts yet</p>
                <p class="billing-empty__subtitle">Add the first account using the button above -- typically a top-level header like "Assets".</p>
              </div>
            } @else {
              <p-table [value]="accounts()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Type</th>
                    <th>Normal Balance</th>
                    <th>Kind</th>
                    <th>Parent</th>
                    <th>Status</th>
                    <th>Cash Flow</th>
                    <th class="account-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-account>
                  <tr>
                    <td class="account-page__code">{{ account.code }}</td>
                    <td>{{ account.name }}</td>
                    <td>{{ account.type }}</td>
                    <td>{{ account.normalBalance }}</td>
                    <td><p-tag [severity]="account.isPostingAccount ? 'info' : 'secondary'" [value]="account.isPostingAccount ? 'Posting' : 'Header'" /></td>
                    <td>{{ parentLabel(account.parentAccountId) }}</td>
                    <td><p-tag [severity]="account.isActive ? 'success' : 'secondary'" [value]="account.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="account-page__cash-flow">
                      <label class="account-page__cash-flow-checkbox">
                        <p-checkbox [ngModel]="account.isCashAccount" (ngModelChange)="setAccountCashFlag(account, $event)" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                        Cash
                      </label>
                      @if (!account.isCashAccount) {
                        <p-select
                          [ngModel]="account.cashFlowCategory"
                          (ngModelChange)="setAccountCashFlowCategory(account, $event)"
                          [ngModelOptions]="{ standalone: true }"
                          [options]="cashFlowCategories"
                          [showClear]="true"
                          placeholder="Uncategorized"
                        />
                      }
                    </td>
                    <td class="account-page__actions-col">
                      <p-button
                        severity="secondary"
                        [text]="true"
                        [label]="account.isActive ? 'Deactivate' : 'Activate'"
                        (onClick)="toggleAccountActive(account)"
                      />
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './account-list.page.scss',
})
export class AccountListPage {
  private readonly accountService = inject(AccountService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly saveAccountDialogOpen = signal(false);
  protected readonly accountTypes = ACCOUNT_TYPES;
  protected readonly cashFlowCategories = CASH_FLOW_CATEGORIES;

  protected readonly accounts = signal<Account[]>([]);
  protected readonly creatingAccount = signal(false);
  protected readonly showInactive = signal(false);
  protected readonly search = signal('');

  protected readonly parentOptions = computed(() =>
    this.accounts().map((account) => ({ id: account.id, label: `${account.code} -- ${account.name}` })),
  );

  private readonly searchChanged = new Subject<string>();

  protected readonly accountForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    type: [null as AccountType | null, Validators.required],
    parentAccountId: [null as string | null],
    isPostingAccount: [true],
    isCashAccount: [false],
    cashFlowCategory: [null as CashFlowCategory | null],
  });

  constructor() {
    this.loadAccounts();

    this.searchChanged.pipe(debounceTime(300)).subscribe((search) => {
      this.search.set(search);
      this.loadAccounts();
    });
  }

  protected onSearchChange(search: string): void {
    this.searchChanged.next(search);
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.loadAccounts();
  }

  protected parentLabel(parentAccountId: string | null): string {
    if (!parentAccountId) {
      return '--';
    }

    const parent = this.accounts().find((account) => account.id === parentAccountId);
    return parent ? `${parent.code} -- ${parent.name}` : '--';
  }

  protected saveAccount(): void {
    if (this.accountForm.invalid) {
      return;
    }

    const value = this.accountForm.getRawValue();
    this.creatingAccount.set(true);

    this.accountService
      .create(
        {
          code: value.code,
          name: value.name,
          type: value.type as AccountType,
          isPostingAccount: value.isPostingAccount,
          parentAccountId: value.parentAccountId,
          isCashAccount: value.isCashAccount,
          cashFlowCategory: value.isCashAccount ? null : value.cashFlowCategory,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveAccountDialogOpen.set(false);
          this.toastService.success('Account created.');
          this.accountForm.reset({ isPostingAccount: true, parentAccountId: null, isCashAccount: false, cashFlowCategory: null });
          this.creatingAccount.set(false);
          this.loadAccounts();
        },
        error: () => {
          this.toastService.error('Failed to create account.');
          this.creatingAccount.set(false);
        },
      });
  }

  protected setAccountCashFlag(account: Account, isCashAccount: boolean): void {
    this.accountService.reclassifyCashFlow(account.id, { isCashAccount, cashFlowCategory: isCashAccount ? null : account.cashFlowCategory }).subscribe({
      next: () => {
        this.toastService.success('Account reclassified.');
        this.loadAccounts();
      },
      error: () => this.toastService.error('Failed to reclassify account.'),
    });
  }

  protected setAccountCashFlowCategory(account: Account, category: CashFlowCategory | null): void {
    this.accountService.reclassifyCashFlow(account.id, { isCashAccount: false, cashFlowCategory: category }).subscribe({
      next: () => {
        this.toastService.success('Account reclassified.');
        this.loadAccounts();
      },
      error: () => this.toastService.error('Failed to reclassify account.'),
    });
  }

  protected async toggleAccountActive(account: Account): Promise<void> {
    const nextActive = !account.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Deactivate account',
        message: `Deactivate "${account.name}"? It will no longer appear in account pickers.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.accountService.setActive(account.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Account activated.' : 'Account deactivated.');
        this.loadAccounts();
      },
      error: () => this.toastService.error('Failed to update account status.'),
    });
  }

  private loadAccounts(): void {
    this.accountService.list(this.showInactive(), this.search() || null).subscribe((accounts) => this.accounts.set(accounts));
  }
}
