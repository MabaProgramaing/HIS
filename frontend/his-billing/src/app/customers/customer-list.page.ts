import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="cust-page">
        <header class="cust-page__header">
          <div>
            <h1>Customers</h1>
            <p class="cust-page__subtitle">AR customer accounts. Credit limits are enforced on sales orders and invoice posting (spec §13) -- see Credit Exposure below.</p>
          </div>
          <p-button label="New Customer" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <div class="cust-page__grid">
          <p-dialog header="New Customer" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="cust-page__form">
              <label class="cust-page__field">
                Code <span class="cust-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="cust-page__field">
                Name <span class="cust-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="cust-page__field">
                Email
                <input pInputText type="email" formControlName="email" />
              </label>
              <label class="cust-page__field">
                Credit Limit
                <input pInputText type="number" min="0" step="0.01" formControlName="creditLimit" />
              </label>
              <label class="cust-page__field">
                Payment Terms (days)
                <input pInputText type="number" min="0" formControlName="paymentTermsDays" />
              </label>
              <div class="cust-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" label="Add Customer" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="cust-page__card-header">
                <span class="cust-page__card-title">Customers</span>
                <label class="cust-page__toggle" for="cust-show-inactive">
                  <p-checkbox inputId="cust-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                  Show inactive
                </label>
              </div>
            </ng-template>

            @if (customers().length === 0) {
              <div class="cust-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-users" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No customers yet</p>
                <p class="billing-empty__subtitle">Add one using the button above.</p>
              </div>
            } @else {
              <p-table [value]="customers()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Email</th>
                    <th>Credit Limit</th>
                    <th>Terms</th>
                    <th>Group</th>
                    <th>Currency</th>
                    <th>Status</th>
                    <th class="cust-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-customer>
                  <tr>
                    <td class="cust-page__code">{{ customer.code }}</td>
                    <td>{{ customer.name }}</td>
                    <td>{{ customer.email }}</td>
                    <td>{{ customer.creditLimit }}</td>
                    <td>{{ customer.paymentTermsDays }}d</td>
                    <td>
                      <p-select
                        [options]="activeGroups()"
                        optionLabel="code"
                        optionValue="id"
                        placeholder="None"
                        [showClear]="true"
                        [ngModel]="customer.customerGroupId"
                        (ngModelChange)="assignGroup(customer, $event)"
                        [ngModelOptions]="{ standalone: true }"
                        [ariaLabel]="'Customer group of ' + customer.name"
                      />
                    </td>
                    <td>
                      <p-select
                        [options]="currencies()"
                        optionLabel="code"
                        optionValue="code"
                        [placeholder]="baseCurrencyCode() + ' (base)'"
                        [showClear]="true"
                        [ngModel]="customer.currencyCode"
                        (ngModelChange)="setCurrency(customer, $event)"
                        [ngModelOptions]="{ standalone: true }"
                        [ariaLabel]="'Invoicing currency of ' + customer.name"
                      />
                    </td>
                    <td><p-tag [severity]="customer.isActive ? 'success' : 'secondary'" [value]="customer.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="cust-page__actions-col">
                      <p-button severity="secondary" [text]="true" [label]="customer.isActive ? 'Deactivate' : 'Activate'" (onClick)="toggleActive(customer)" />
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
                <span class="cust-page__card-title">Credit Exposure</span>
                <label class="cust-page__toggle">
                  When a limit is exceeded
                  <p-select
                    [options]="actionOptions"
                    optionLabel="label"
                    optionValue="value"
                    [ngModel]="policyAction()"
                    (ngModelChange)="setPolicy($event)"
                    [disabled]="!canManageCredit()"
                    [ngModelOptions]="{ standalone: true }"
                    ariaLabel="System-wide credit limit action"
                  />
                </label>
              </div>
            </ng-template>
            <p class="cust-page__subtitle">
              Exposure = outstanding invoices + confirmed sales orders not yet invoiced. Overdue is the part of outstanding already past
              its payment terms. A limit of 0 means no limit. A customer's own action wins over the system-wide one.
            </p>
            @if (exposures().length === 0) {
              <div class="cust-page__empty">
                <p class="billing-empty__subtitle">No customers yet.</p>
              </div>
            } @else {
              <p-table [value]="exposures()" dataKey="customerId" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Customer</th>
                    <th class="cust-page__num">Credit Limit</th>
                    <th class="cust-page__num">Outstanding</th>
                    <th class="cust-page__num">Overdue</th>
                    <th class="cust-page__num">Open Orders</th>
                    <th class="cust-page__num">Exposure</th>
                    <th class="cust-page__num">Available</th>
                    <th>On Breach</th>
                    @if (canManageCredit()) {
                      <th class="cust-page__actions-col">Actions</th>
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
                          [attr.aria-label]="'Credit limit of ' + row.customerName"
                        />
                      } @else {
                        {{ row.hasLimit ? (row.creditLimit | number: '1.2-2') : 'None' }}
                      }
                    </td>
                    <td class="cust-page__num">{{ row.outstandingInvoices | number: '1.2-2' }}</td>
                    <td class="cust-page__num">{{ row.overdueAmount | number: '1.2-2' }}</td>
                    <td class="cust-page__num">{{ row.openOrders | number: '1.2-2' }}</td>
                    <td class="cust-page__num">{{ row.exposure | number: '1.2-2' }}</td>
                    <td class="cust-page__num">
                      @if (row.availableCredit === null) {
                        <span>Unlimited</span>
                      } @else {
                        <p-tag [severity]="row.isOverLimit ? 'danger' : 'success'" [value]="(row.availableCredit | number: '1.2-2') ?? ''" />
                      }
                    </td>
                    <td>
                      @if (canManageCredit()) {
                        <p-select
                          [options]="actionOptions"
                          optionLabel="label"
                          optionValue="value"
                          placeholder="Policy default"
                          [showClear]="true"
                          [ngModel]="draftAction(row)"
                          (ngModelChange)="setDraftAction(row, $event)"
                          [ngModelOptions]="{ standalone: true }"
                          [ariaLabel]="'Credit limit action of ' + row.customerName"
                        />
                      } @else {
                        {{ actionLabel(row.effectiveAction) }}{{ row.customerAction ? '' : ' (policy)' }}
                      }
                    </td>
                    @if (canManageCredit()) {
                      <td class="cust-page__actions-col">
                        <p-button severity="secondary" [text]="true" label="Save" [disabled]="!isDirty(row)" (onClick)="saveTerms(row)" />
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
            <p-button label="New Customer Group" icon="pi pi-plus" (onClick)="createGroupDialogOpen.set(true)" />
          </div>
          <p-dialog header="New Customer Group" [modal]="true" [(visible)]="createGroupDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <p class="cust-page__subtitle">A classification such as Wholesale or Corporate that discounts can be granted to as a whole (spec §42 Customer Group Discount).</p>
            <form [formGroup]="groupForm" (ngSubmit)="createGroup()" class="cust-page__form">
              <label class="cust-page__field">
                Code <span class="cust-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="cust-page__field">
                Name (English) <span class="cust-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="nameEn" />
              </label>
              <label class="cust-page__field">
                Name (Arabic)
                <input pInputText formControlName="nameAr" dir="rtl" lang="ar" />
              </label>
              <div class="cust-page__form-actions">
                <p-button type="submit" [loading]="creatingGroup()" [disabled]="groupForm.invalid" label="Add Group" severity="secondary" />
              </div>
            </form>
          </p-dialog>

          <p-card header="Customer Groups">
            @if (groups().length === 0) {
              <div class="cust-page__empty">
                <p class="billing-empty__subtitle">No customer groups yet.</p>
              </div>
            } @else {
              <p-table [value]="groups()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Arabic Name</th>
                    <th>Customers</th>
                    <th>Status</th>
                    <th class="cust-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-group>
                  <tr>
                    <td class="cust-page__code">{{ group.code }}</td>
                    <td>{{ group.nameEn }}</td>
                    <td dir="rtl" lang="ar">{{ group.nameAr }}</td>
                    <td>{{ group.customerCount }}</td>
                    <td><p-tag [severity]="group.isActive ? 'success' : 'secondary'" [value]="group.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="cust-page__actions-col">
                      <p-button severity="secondary" [text]="true" [label]="group.isActive ? 'Deactivate' : 'Activate'" (onClick)="toggleGroupActive(group)" />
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
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly creditService = inject(CreditService);
  private readonly authService = inject(AuthService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly createGroupDialogOpen = signal(false);
  protected readonly actionOptions = CREDIT_LIMIT_ACTION_OPTIONS;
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
    return this.actionOptions.find((o) => o.value === action)?.label ?? action;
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
      this.toastService.error('A credit limit cannot be negative.');
      return;
    }

    this.creditService.setTerms(row.customerId, limit, this.draftAction(row)).subscribe({
      next: () => {
        this.toastService.success(`Credit terms of ${row.customerName} saved.`);
        this.drafts.update((all) => {
          const { [row.customerId]: _saved, ...rest } = all;
          return rest;
        });
        this.loadCredit();
        this.loadCustomers();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to save credit terms.'),
    });
  }

  protected setPolicy(action: CreditLimitAction): void {
    this.creditService.setPolicy(action).subscribe({
      next: () => {
        this.toastService.success('Credit policy saved.');
        this.loadCredit();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to save the credit policy.'),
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
        this.toastService.success(`${customer.code} is now invoiced in ${currencyCode ?? this.baseCurrencyCode()}.`);
        this.loadCustomers();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to set the currency.'),
    });
  }

  protected assignGroup(customer: Customer, customerGroupId: string | null): void {
    this.customerService.assignGroup(customer.id, customerGroupId).subscribe({
      next: () => {
        this.toastService.success(customerGroupId ? 'Customer group assigned.' : 'Customer group cleared.');
        this.loadCustomers();
        this.loadGroups();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to assign customer group.'),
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
        this.toastService.success('Customer group created.');
        this.groupForm.reset({ code: '', nameEn: '', nameAr: '' });
        this.creatingGroup.set(false);
        this.loadGroups();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? 'Failed to create customer group.');
        this.creatingGroup.set(false);
      },
    });
  }

  protected toggleGroupActive(group: CustomerGroup): void {
    this.customerService.setGroupActive(group.id, !group.isActive).subscribe({
      next: () => {
        this.toastService.success(group.isActive ? 'Customer group deactivated.' : 'Customer group activated.');
        this.loadGroups();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to update customer group.'),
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
        this.toastService.success('Customer created.');
        this.form.reset({ creditLimit: 0, paymentTermsDays: 30 });
        this.creating.set(false);
        this.loadCustomers();
        this.loadCredit();
      },
      error: () => {
        this.toastService.error('Failed to create customer.');
        this.creating.set(false);
      },
    });
  }

  protected async toggleActive(customer: Customer): Promise<void> {
    const nextActive = !customer.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Deactivate customer',
        message: `Deactivate "${customer.name}"? It will no longer appear in pickers.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.customerService.setActive(customer.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Customer activated.' : 'Customer deactivated.');
        this.loadCustomers();
      },
      error: () => this.toastService.error('Failed to update customer status.'),
    });
  }

  private loadGroups(): void {
    this.customerService.listGroups(true).subscribe((groups) => this.groups.set(groups));
  }

  private loadCustomers(): void {
    this.customerService.list(this.showInactive()).subscribe((customers) => this.customers.set(customers));
  }
}
