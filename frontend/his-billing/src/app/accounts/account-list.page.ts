import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
    CheckboxModule,
    InputTextModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="account-page">
        <p-dialog [header]="'accounts.newAccount' | translate" [modal]="true" [(visible)]="saveAccountDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <p class="account-page__hint">{{ 'accounts.headerHint' | translate }}</p>
          <form [formGroup]="accountForm" (ngSubmit)="saveAccount()" class="account-page__form">
            <label class="account-page__field">
              {{ 'common.code' | translate }} <span class="account-page__required" aria-hidden="true">*</span>
              <input pInputText formControlName="code" />
            </label>
            <label class="account-page__field">
              {{ 'common.name' | translate }} <span class="account-page__required" aria-hidden="true">*</span>
              <input pInputText formControlName="name" />
            </label>
            <label class="account-page__field">
              {{ 'common.type' | translate }} <span class="account-page__required" aria-hidden="true">*</span>
              <p-select formControlName="type" [options]="accountTypes()" optionLabel="label" optionValue="value" [placeholder]="'accounts.selectType' | translate" />
            </label>
            <label class="account-page__field">
              {{ 'accounts.parentAccount' | translate }}
              <p-select
                formControlName="parentAccountId"
                [options]="parentOptions()"
                optionLabel="label"
                optionValue="id"
                [showClear]="true"
                [placeholder]="'accounts.noneTopLevel' | translate"
              />
            </label>
            <label class="account-page__checkbox">
              <p-checkbox formControlName="isPostingAccount" [binary]="true" inputId="account-posting" />
              {{ 'accounts.postingAccountLabel' | translate }}
            </label>
            <label class="account-page__checkbox">
              <p-checkbox formControlName="isCashAccount" [binary]="true" inputId="account-cash" />
              {{ 'accounts.cashAccountLabel' | translate }}
            </label>
            @if (!accountForm.value.isCashAccount) {
              <label class="account-page__field">
                {{ 'accounts.cashFlowCategory' | translate }}
                <p-select formControlName="cashFlowCategory" [options]="cashFlowCategories()" optionLabel="label" optionValue="value" [showClear]="true" [placeholder]="'accounts.uncategorized' | translate" />
              </label>
            }
            <div class="account-page__form-actions">
              <p-button type="submit" [loading]="creatingAccount()" [disabled]="accountForm.invalid" [label]="'accounts.addAccount' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="accounts()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'accounts.accounts' | translate"
          [description]="'accounts.subtitle' | translate"
          [searchable]="true"
          [search]="search()"
          (searchChange)="onSearchChange($event)"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="showInactive.set(false); loadAccounts()"
          [rowActions]="rowActions()"
        >
          <p-button toolbar-actions [label]="'accounts.newAccount' | translate" icon="pi pi-plus" (onClick)="saveAccountDialogOpen.set(true)" />
          <ng-template glFilters>
            <label class="account-page__toggle" for="account-show-inactive">
              <p-checkbox inputId="account-show-inactive" [ngModel]="showInactive()" (ngModelChange)="showInactive.set($event); loadAccounts()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
              {{ 'common.showInactive' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="kind" let-account>
            <p-tag [severity]="account.isPostingAccount ? 'info' : 'secondary'" [value]="(account.isPostingAccount ? 'accounts.posting' : 'accounts.header') | translate" />
          </ng-template>
          <ng-template glCell="status" let-account>
            <p-tag [severity]="account.isActive ? 'success' : 'secondary'" [value]="(account.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
          <ng-template glCell="cashFlow" let-account>
            <div class="account-page__cash-flow">
              <label class="account-page__cash-flow-checkbox">
                <p-checkbox [ngModel]="account.isCashAccount" (ngModelChange)="setAccountCashFlag(account, $event)" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                {{ 'accounts.cash' | translate }}
              </label>
              @if (!account.isCashAccount) {
                <p-select
                  [ngModel]="account.cashFlowCategory"
                  (ngModelChange)="setAccountCashFlowCategory(account, $event)"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="cashFlowCategories()"
                  optionLabel="label"
                  optionValue="value"
                  [showClear]="true"
                  [placeholder]="'accounts.uncategorized' | translate"
                />
              }
            </div>
          </ng-template>
        </gl-data-table>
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
  private readonly translate = inject(TranslateService);

  protected readonly saveAccountDialogOpen = signal(false);
  protected readonly accountTypes = computed(() => {
    this.translate.currentLang();
    return ACCOUNT_TYPES.map((value) => ({ value, label: this.translate.instant(`accounts.types.${value}`) }));
  });
  protected readonly cashFlowCategories = computed(() => {
    this.translate.currentLang();
    return CASH_FLOW_CATEGORIES.map((value) => ({ value, label: this.translate.instant(`accounts.cashFlowCategories.${value}`) }));
  });

  protected readonly accounts = signal<Account[]>([]);
  protected readonly creatingAccount = signal(false);
  protected readonly showInactive = signal(false);
  protected readonly search = signal('');

  protected readonly parentOptions = computed(() =>
    this.accounts().map((account) => ({ id: account.id, label: `${account.code} -- ${account.name}` })),
  );

  protected readonly accountForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    type: [null as AccountType | null, Validators.required],
    parentAccountId: [null as string | null],
    isPostingAccount: [true],
    isCashAccount: [false],
    cashFlowCategory: [null as CashFlowCategory | null],
  });

  protected readonly activeFilterSummary = computed(() => (this.showInactive() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly columns = computed<DataTableColumn<Account>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'type', header: this.translate.instant('common.type'), cell: (row) => this.translate.instant('accounts.types.' + row.type) },
      { key: 'normalBalance', header: this.translate.instant('accounts.normalBalance'), cell: (row) => this.translate.instant('accounts.normalBalances.' + row.normalBalance) },
      { key: 'kind', header: this.translate.instant('accounts.kind'), exportable: false },
      { key: 'parent', header: this.translate.instant('accounts.parent'), cell: (row) => this.parentLabel(row.parentAccountId) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'cashFlow', header: this.translate.instant('accounts.cashFlow'), exportable: false },
    ];
  });

  protected readonly rowActions = computed(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-sync',
        label: this.translate.instant('common.activate'),
        visible: (row: Account) => !row.isActive,
        onClick: (row: Account) => this.toggleAccountActive(row),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger' as const,
        visible: (row: Account) => row.isActive,
        onClick: (row: Account) => this.toggleAccountActive(row),
      },
    ];
  });

  constructor() {
    this.loadAccounts();
  }

  protected onSearchChange(search: string): void {
    this.search.set(search);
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
          this.toastService.success(this.translate.instant('accounts.toast.created'));
          this.accountForm.reset({ isPostingAccount: true, parentAccountId: null, isCashAccount: false, cashFlowCategory: null });
          this.creatingAccount.set(false);
          this.loadAccounts();
        },
        error: () => {
          this.toastService.error(this.translate.instant('accounts.toast.createFailed'));
          this.creatingAccount.set(false);
        },
      });
  }

  protected setAccountCashFlag(account: Account, isCashAccount: boolean): void {
    this.accountService.reclassifyCashFlow(account.id, { isCashAccount, cashFlowCategory: isCashAccount ? null : account.cashFlowCategory }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('accounts.toast.reclassified'));
        this.loadAccounts();
      },
      error: () => this.toastService.error(this.translate.instant('accounts.toast.reclassifyFailed')),
    });
  }

  protected setAccountCashFlowCategory(account: Account, category: CashFlowCategory | null): void {
    this.accountService.reclassifyCashFlow(account.id, { isCashAccount: false, cashFlowCategory: category }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('accounts.toast.reclassified'));
        this.loadAccounts();
      },
      error: () => this.toastService.error(this.translate.instant('accounts.toast.reclassifyFailed')),
    });
  }

  protected async toggleAccountActive(account: Account): Promise<void> {
    const nextActive = !account.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('accounts.confirmDeactivate.title'),
        message: this.translate.instant('accounts.confirmDeactivate.message', { name: account.name }),
        confirmLabel: this.translate.instant('common.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.accountService.setActive(account.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'accounts.toast.activated' : 'accounts.toast.deactivated'));
        this.loadAccounts();
      },
      error: () => this.toastService.error(this.translate.instant('accounts.toast.statusFailed')),
    });
  }

  protected loadAccounts(): void {
    this.accountService.list(this.showInactive(), this.search() || null).subscribe((accounts) => this.accounts.set(accounts));
  }
}
