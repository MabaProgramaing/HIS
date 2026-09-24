import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Customer, CustomerGroup } from './customer.models';
import { CustomerService } from './customer.service';

@Component({
  selector: 'his-billing-customer-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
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
            <p class="cust-page__subtitle">AR customer accounts. Credit management (limit checks/blocking) is not built yet -- the limit is captured as reference data only.</p>
          </div>
        </header>

        <div class="cust-page__grid">
          <p-card header="New Customer">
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
          </p-card>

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
                <p class="billing-empty__subtitle">Add one using the form on the left.</p>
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

        <div class="cust-page__grid">
          <p-card header="New Customer Group">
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
          </p-card>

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
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly customers = signal<Customer[]>([]);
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
    this.loadGroups();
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
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.customerService.create({ ...value, email: value.email || null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Customer created.');
        this.form.reset({ creditLimit: 0, paymentTermsDays: 30 });
        this.creating.set(false);
        this.loadCustomers();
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
