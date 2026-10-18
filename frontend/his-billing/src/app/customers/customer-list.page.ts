import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, AuthService, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { CREDIT_LIMIT_ACTION_OPTIONS, CreditExposure, CreditLimitAction } from '../credit/credit.models';
import { CreditService } from '../credit/credit.service';
import { Currency } from '../currencies/currency.models';
import { CurrencyService } from '../currencies/currency.service';
import { Customer, CustomerGroup } from './customer.models';
import { CustomerService } from './customer.service';

@Component({
  selector: 'his-billing-customer-list-page',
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
    CheckboxModule,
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

      <div class="cust-page">
        <header class="cust-page__header">
          <div>
            <h1>{{ 'customers.title' | translate }}</h1>
            <p class="cust-page__subtitle">{{ 'customers.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'customers.newCustomer' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <div class="cust-page__grid">
          <p-dialog [header]="'customers.newCustomer' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="cust-page__form">
              <label class="cust-page__field">
                {{ 'common.code' | translate }} <span class="cust-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="cust-page__field">
                {{ 'common.name' | translate }} <span class="cust-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="cust-page__field">
                {{ 'customers.email' | translate }}
                <input pInputText type="email" formControlName="email" />
              </label>
              <label class="cust-page__field">
                {{ 'customers.creditLimit' | translate }}
                <input pInputText type="number" min="0" step="0.01" formControlName="creditLimit" />
              </label>
              <label class="cust-page__field">
                {{ 'customers.paymentTermsDays' | translate }}
                <input pInputText type="number" min="0" formControlName="paymentTermsDays" />
              </label>
              <div class="cust-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" [label]="'customers.addCustomer' | translate" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="cust-page__card-header">
                <span class="cust-page__card-title">{{ 'customers.title' | translate }}</span>
                <label class="cust-page__toggle" for="cust-show-inactive">
                  <p-checkbox inputId="cust-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>
            </ng-template>

            @if (customers().length === 0) {
              <div class="cust-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-users" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'customers.emptyTitle' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'customers.emptySubtitle' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="customers()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'customers.email' | translate }}</th>
                    <th>{{ 'customers.creditLimit' | translate }}</th>
                    <th>{{ 'customers.terms' | translate }}</th>
                    <th>{{ 'customers.group' | translate }}</th>
                    <th>{{ 'common.currency' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="cust-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-customer>
                  <tr>
                    <td class="cust-page__code">{{ customer.code }}</td>
                    <td>{{ customer.name }}</td>
                    <td>{{ customer.email }}</td>
                    <td>{{ customer.creditLimit }}</td>
                    <td>{{ 'customers.daysShort' | translate: { days: customer.paymentTermsDays } }}</td>
                    <td>
                      <p-select
                        [options]="activeGroups()"
                        optionLabel="code"
                        optionValue="id"
                        [placeholder]="'common.none' | translate"
                        [showClear]="true"
                        [ngModel]="customer.customerGroupId"
                        (ngModelChange)="assignGroup(customer, $event)"
                        [ngModelOptions]="{ standalone: true }"
                        [ariaLabel]="'customers.groupOf' | translate: { name: customer.name }"
                      />
                    </td>
                    <td>
                      <p-select
                        [options]="currencies()"
                        optionLabel="code"
                        optionValue="code"
                        [placeholder]="'customers.baseCurrency' | translate: { code: baseCurrencyCode() }"
                        [showClear]="true"
                        [ngModel]="customer.currencyCode"
                        (ngModelChange)="setCurrency(customer, $event)"
                        [ngModelOptions]="{ standalone: true }"
                        [ariaLabel]="'customers.currencyOf' | translate: { name: customer.name }"
                      />
                    </td>
                    <td><p-tag [severity]="customer.isActive ? 'success' : 'secondary'" [value]="(customer.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="cust-page__actions-col">
                      <p-button severity="secondary" [text]="true" [label]="(customer.isActive ? 'common.deactivate' : 'common.activate') | translate" (onClick)="toggleActive(customer)" />
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        </div>

        @if (canReadCredit()) {
          <p-card>
            <ng-template #header>
              <div class="cust-page__card-header">
                <span class="cust-page__card-title">{{ 'customers.credit.title' | translate }}</span>
                <label class="cust-page__toggle">
                  {{ 'customers.credit.whenExceeded' | translate }}
                  <p-select
                    [options]="actionOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [ngModel]="policyAction()"
                    (ngModelChange)="setPolicy($event)"
                    [disabled]="!canManageCredit()"
                    [ngModelOptions]="{ standalone: true }"
                    [ariaLabel]="'customers.credit.systemAction' | translate"
                  />
                </label>
              </div>
            </ng-template>
            <p class="cust-page__subtitle">{{ 'customers.credit.subtitle' | translate }}</p>
            @if (exposures().length === 0) {
              <div class="cust-page__empty">
                <p class="billing-empty__subtitle">{{ 'customers.credit.empty' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="exposures()" dataKey="customerId" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.customer' | translate }}</th>
                    <th class="cust-page__num">{{ 'customers.creditLimit' | translate }}</th>
                    <th class="cust-page__num">{{ 'customers.credit.outstanding' | translate }}</th>
                    <th class="cust-page__num">{{ 'customers.credit.overdue' | translate }}</th>
                    <th class="cust-page__num">{{ 'customers.credit.openOrders' | translate }}</th>
                    <th class="cust-page__num">{{ 'customers.credit.exposure' | translate }}</th>
                    <th class="cust-page__num">{{ 'customers.credit.available' | translate }}</th>
                    <th>{{ 'customers.credit.onBreach' | translate }}</th>
                    @if (canManageCredit()) {
                      <th class="cust-page__actions-col">{{ 'common.actions' | translate }}</th>
                    }
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td><span class="cust-page__code">{{ row.customerCode }}</span> {{ row.customerName }}</td>
                    <td class="cust-page__num">
                      @if (canManageCredit()) {
                        <input
                          pInputText
                          type="number"
                          min="0"
                          step="0.01"
                          class="cust-page__limit-input"
                          [ngModel]="draftLimit(row)"
                          (ngModelChange)="setDraftLimit(row, $event)"
                          [ngModelOptions]="{ standalone: true }"
                          [attr.aria-label]="'customers.credit.limitOf' | translate: { name: row.customerName }"
                        />
                      } @else {
                        {{ row.hasLimit ? (row.creditLimit | number: '1.2-2') : ('common.none' | translate) }}
                      }
                    </td>
                    <td class="cust-page__num">{{ row.outstandingInvoices | number: '1.2-2' }}</td>
                    <td class="cust-page__num">{{ row.overdueAmount | number: '1.2-2' }}</td>
                    <td class="cust-page__num">{{ row.openOrders | number: '1.2-2' }}</td>
                    <td class="cust-page__num">{{ row.exposure | number: '1.2-2' }}</td>
                    <td class="cust-page__num">
                      @if (row.availableCredit === null) {
                        <span>{{ 'customers.credit.unlimited' | translate }}</span>
                      } @else {
                        <p-tag [severity]="row.isOverLimit ? 'danger' : 'success'" [value]="(row.availableCredit | number: '1.2-2') ?? ''" />
                      }
                    </td>
                    <td>
                      @if (canManageCredit()) {
                        <p-select
                          [options]="actionOptions()"
                          optionLabel="label"
                          optionValue="value"
                          [placeholder]="'customers.credit.policyDefault' | translate"
                          [showClear]="true"
                          [ngModel]="draftAction(row)"
                          (ngModelChange)="setDraftAction(row, $event)"
                          [ngModelOptions]="{ standalone: true }"
                          [ariaLabel]="'customers.credit.actionOf' | translate: { name: row.customerName }"
                        />
                      } @else {
                        {{ actionLabel(row.effectiveAction) }}{{ row.customerAction ? '' : ' ' + ('customers.credit.policySuffix' | translate) }}
                      }
                    </td>
                    @if (canManageCredit()) {
                      <td class="cust-page__actions-col">
                        <p-button severity="secondary" [text]="true" [label]="'common.save' | translate" [disabled]="!isDirty(row)" (onClick)="saveTerms(row)" />
                      </td>
                    }
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        }

        <div class="cust-page__grid">
          <div class="billing-actions-row">
            <p-button [label]="'customers.groups.newGroup' | translate" icon="pi pi-plus" (onClick)="createGroupDialogOpen.set(true)" />
          </div>
          <p-dialog [header]="'customers.groups.newGroup' | translate" [modal]="true" [(visible)]="createGroupDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="cust-page__subtitle">{{ 'customers.groups.subtitle' | translate }}</p>
            <form [formGroup]="groupForm" (ngSubmit)="createGroup()" class="cust-page__form">
              <label class="cust-page__field">
                {{ 'common.code' | translate }} <span class="cust-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="cust-page__field">
                {{ 'customers.groups.nameEn' | translate }} <span class="cust-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="nameEn" />
              </label>
              <label class="cust-page__field">
                {{ 'customers.groups.nameAr' | translate }}
                <input pInputText formControlName="nameAr" dir="rtl" lang="ar" />
              </label>
              <div class="cust-page__form-actions">
                <p-button type="submit" [loading]="creatingGroup()" [disabled]="groupForm.invalid" [label]="'customers.groups.addGroup' | translate" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <p-card [header]="'customers.groups.title' | translate">
            @if (groups().length === 0) {
              <div class="cust-page__empty">
                <p class="billing-empty__subtitle">{{ 'customers.groups.empty' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="groups()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'customers.groups.arabicName' | translate }}</th>
                    <th>{{ 'customers.title' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="cust-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-group>
                  <tr>
                    <td class="cust-page__code">{{ group.code }}</td>
                    <td>{{ group.nameEn }}</td>
                    <td dir="rtl" lang="ar">{{ group.nameAr }}</td>
                    <td>{{ group.customerCount }}</td>
                    <td><p-tag [severity]="group.isActive ? 'success' : 'secondary'" [value]="(group.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="cust-page__actions-col">
                      <p-button severity="secondary" [text]="true" [label]="(group.isActive ? 'common.deactivate' : 'common.activate') | translate" (onClick)="toggleGroupActive(group)" />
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
  styleUrl: './customer-list.page.scss',
})
export class CustomerListPage {
  private readonly customerService = inject(CustomerService);
  private readonly currencyService = inject(CurrencyService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly creditService = inject(CreditService);
  private readonly authService = inject(AuthService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly createGroupDialogOpen = signal(false);
  protected readonly actionOptions = computed(() => {
    this.translate.currentLang();
    return CREDIT_LIMIT_ACTION_OPTIONS.map((o) => ({ value: o.value, label: this.translate.instant(`credit.limitAction.${o.value}`) }));
  });
  protected readonly canReadCredit = computed(() => this.hasPermission('billing:credit:read'));
  protected readonly canManageCredit = computed(() => this.hasPermission('billing:credit:manage'));
  protected readonly exposures = signal<CreditExposure[]>([]);
  protected readonly policyAction = signal<CreditLimitAction>('Block');
  private readonly drafts = signal<Record<string, { limit: number; action: CreditLimitAction | null }>>({});

  protected readonly customers = signal<Customer[]>([]);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly baseCurrencyCode = computed(() => this.currencies().find((c) => c.isBaseCurrency)?.code ?? '');
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);
  protected readonly groups = signal<CustomerGroup[]>([]);
  protected readonly creatingGroup = signal(false);
  protected readonly activeGroups = computed(() => this.groups().filter((g) => g.isActive));

  protected readonly groupForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    nameEn: ['', Validators.required],
    nameAr: [''],
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    email: [''],
    creditLimit: [0, [Validators.min(0)]],
    paymentTermsDays: [30, [Validators.min(0)]],
  });

  constructor() {
    this.loadCustomers();
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
    this.loadGroups();
    this.loadCredit();
  }

  protected actionLabel(action: CreditLimitAction): string {
    return this.actionOptions().find((o) => o.value === action)?.label ?? action;
  }

  protected draftLimit(row: CreditExposure): number {
    return this.drafts()[row.customerId]?.limit ?? row.creditLimit;
  }

  protected draftAction(row: CreditExposure): CreditLimitAction | null {
    const draft = this.drafts()[row.customerId];
    return draft ? draft.action : row.customerAction;
  }

  protected setDraftLimit(row: CreditExposure, limit: number | string | null): void {
    this.drafts.update((all) => ({ ...all, [row.customerId]: { limit: Number(limit) || 0, action: this.draftAction(row) } }));
  }

  protected setDraftAction(row: CreditExposure, action: CreditLimitAction | null): void {
    this.drafts.update((all) => ({ ...all, [row.customerId]: { limit: this.draftLimit(row), action: action ?? null } }));
  }

  protected isDirty(row: CreditExposure): boolean {
    const draft = this.drafts()[row.customerId];
    return !!draft && (draft.limit !== row.creditLimit || draft.action !== row.customerAction);
  }

  protected saveTerms(row: CreditExposure): void {
    const limit = this.draftLimit(row);

    if (limit < 0) {
      this.toastService.error(this.translate.instant('customers.credit.negativeLimit'));
      return;
    }

    this.creditService.setTerms(row.customerId, limit, this.draftAction(row)).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('customers.credit.termsSaved', { name: row.customerName }));
        this.drafts.update((all) => {
          const { [row.customerId]: _saved, ...rest } = all;
          return rest;
        });
        this.loadCredit();
        this.loadCustomers();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('customers.credit.termsFailed')),
    });
  }

  protected setPolicy(action: CreditLimitAction): void {
    this.creditService.setPolicy(action).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('customers.credit.policySaved'));
        this.loadCredit();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('customers.credit.policyFailed')),
    });
  }

  private hasPermission(code: string): boolean {
    return this.authService.currentUser()?.permissions.includes(code) ?? false;
  }

  private loadCredit(): void {
    if (!this.canReadCredit()) {
      return;
    }

    this.creditService.policy().subscribe((policy) => this.policyAction.set(policy.limitAction));
    this.creditService.exposures(this.showInactive()).subscribe((rows) => this.exposures.set(rows));
  }

  /** Only invoices drafted afterwards pick the new currency up; existing ones keep theirs. */
  protected setCurrency(customer: Customer, currencyCode: string | null): void {
    this.customerService.setCurrency(customer.id, currencyCode).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('customers.currencySet', { code: customer.code, currency: currencyCode ?? this.baseCurrencyCode() }));
        this.loadCustomers();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('customers.currencyFailed')),
    });
  }

  protected assignGroup(customer: Customer, customerGroupId: string | null): void {
    this.customerService.assignGroup(customer.id, customerGroupId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(customerGroupId ? 'customers.groups.assigned' : 'customers.groups.cleared'));
        this.loadCustomers();
        this.loadGroups();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('customers.groups.assignFailed')),
    });
  }

  protected createGroup(): void {
    if (this.groupForm.invalid) {
      return;
    }

    const value = this.groupForm.getRawValue();
    this.creatingGroup.set(true);

    this.customerService.createGroup({ code: value.code, nameEn: value.nameEn, nameAr: value.nameAr || null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.createGroupDialogOpen.set(false);
        this.toastService.success(this.translate.instant('customers.groups.created'));
        this.groupForm.reset({ code: '', nameEn: '', nameAr: '' });
        this.creatingGroup.set(false);
        this.loadGroups();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('customers.groups.createFailed'));
        this.creatingGroup.set(false);
      },
    });
  }

  protected toggleGroupActive(group: CustomerGroup): void {
    this.customerService.setGroupActive(group.id, !group.isActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(group.isActive ? 'customers.groups.deactivated' : 'customers.groups.activated'));
        this.loadGroups();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('customers.groups.updateFailed')),
    });
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.loadCustomers();
    this.loadCredit();
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.customerService.create({ ...value, email: value.email || null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.saveDialogOpen.set(false);
        this.toastService.success(this.translate.instant('customers.created'));
        this.form.reset({ creditLimit: 0, paymentTermsDays: 30 });
        this.creating.set(false);
        this.loadCustomers();
        this.loadCredit();
      },
      error: () => {
        this.toastService.error(this.translate.instant('customers.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected async toggleActive(customer: Customer): Promise<void> {
    const nextActive = !customer.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('customers.deactivateTitle'),
        message: this.translate.instant('customers.deactivateMessage', { name: customer.name }),
        confirmLabel: this.translate.instant('common.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.customerService.setActive(customer.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'customers.activated' : 'customers.deactivated'));
        this.loadCustomers();
      },
      error: () => this.toastService.error(this.translate.instant('customers.statusFailed')),
    });
  }

  private loadGroups(): void {
    this.customerService.listGroups(true).subscribe((groups) => this.groups.set(groups));
  }

  private loadCustomers(): void {
    this.customerService.list(this.showInactive()).subscribe((customers) => this.customers.set(customers));
  }
}
