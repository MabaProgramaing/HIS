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
    CardModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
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

      <div class="account-page">
        <header class="account-page__header">
          <div>
            <h1>{{ 'accounts.title' | translate }}</h1>
            <p class="account-page__subtitle">{{ 'accounts.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'accounts.newAccount' | translate" icon="pi pi-plus" (onClick)="saveAccountDialogOpen.set(true)" />
        </header>

        <div class="account-page__grid">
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

          <p-card>
            <ng-template #header>
              <div class="account-page__card-header">
                <span class="account-page__card-title">{{ 'accounts.accounts' | translate }}</span>
                <label class="account-page__toggle" for="account-show-inactive">
                  <p-checkbox
                    inputId="account-show-inactive"
                    [ngModel]="showInactive()"
                    (ngModelChange)="toggleShowInactive()"
                    [binary]="true"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>
            </ng-template>

            <p-iconfield class="account-page__search">
              <p-inputicon styleClass="pi pi-search" />
              <input
                pInputText
                [placeholder]="'accounts.searchPlaceholder' | translate"
                [ngModel]="search()"
                (ngModelChange)="onSearchChange($event)"
                [ngModelOptions]="{ standalone: true }"
              />
            </p-iconfield>

            @if (accounts().length === 0) {
              <div class="account-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-sitemap" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'accounts.emptyTitle' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'accounts.emptyHint' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="accounts()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'common.type' | translate }}</th>
                    <th>{{ 'accounts.normalBalance' | translate }}</th>
                    <th>{{ 'accounts.kind' | translate }}</th>
                    <th>{{ 'accounts.parent' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th>{{ 'accounts.cashFlow' | translate }}</th>
                    <th class="account-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-account>
                  <tr>
                    <td class="account-page__code">{{ account.code }}</td>
                    <td>{{ account.name }}</td>
                    <td>{{ ('accounts.types.' + account.type) | translate }}</td>
                    <td>{{ ('accounts.normalBalances.' + account.normalBalance) | translate }}</td>
                    <td><p-tag [severity]="account.isPostingAccount ? 'info' : 'secondary'" [value]="(account.isPostingAccount ? 'accounts.posting' : 'accounts.header') | translate" /></td>
                    <td>{{ parentLabel(account.parentAccountId) }}</td>
                    <td><p-tag [severity]="account.isActive ? 'success' : 'secondary'" [value]="(account.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="account-page__cash-flow">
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
                    </td>
                    <td class="account-page__actions-col">
                      <p-button
                        severity="secondary"
                        [text]="true"
                        [label]="(account.isActive ? 'common.deactivate' : 'common.activate') | translate"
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

  private loadAccounts(): void {
    this.accountService.list(this.showInactive(), this.search() || null).subscribe((accounts) => this.accounts.set(accounts));
  }
}
