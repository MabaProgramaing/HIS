import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService, type AppError } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Currency } from '../currencies/currency.models';
import { CurrencyService } from '../currencies/currency.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Supplier, SupplierInvoiceAccuracy, SupplierProcurementStatus } from './supplier.models';
import { SupplierService } from './supplier.service';

@Component({
  selector: 'his-billing-supplier-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DecimalPipe,
    DialogModule,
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

      <div class="supp-page">
        <header class="supp-page__header">
          <div>
            <h1>Suppliers</h1>
            <p class="supp-page__subtitle">AP supplier accounts.</p>
          </div>
          <p-button label="New Supplier" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <div class="supp-page__grid">
          <p-dialog header="New Supplier" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="supp-page__form">
              <label class="supp-page__field">
                Code <span class="supp-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="supp-page__field">
                Name <span class="supp-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="supp-page__field">
                Email
                <input pInputText type="email" formControlName="email" />
              </label>
              <label class="supp-page__field">
                Payment Terms (days)
                <input pInputText type="number" min="0" formControlName="paymentTermsDays" />
              </label>
              <div class="supp-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" label="Add Supplier" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="supp-page__card-header">
                <span class="supp-page__card-title">Suppliers</span>
                <label class="supp-page__toggle" for="supp-show-inactive">
                  <p-checkbox inputId="supp-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                  Show inactive
                </label>
              </div>
            </ng-template>

            @if (suppliers().length === 0) {
              <div class="supp-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No suppliers yet</p>
                <p class="billing-empty__subtitle">Add one using the button above.</p>
              </div>
            } @else {
              <p-table [value]="suppliers()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Email</th>
                    <th>Terms</th>
                    <th>Currency</th>
                    <th>Status</th>
                    <th>Procurement</th>
                    <th>Invoice accuracy</th>
                    <th>Owed / limit</th>
                    <th class="supp-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-supplier>
                  <tr>
                    <td class="supp-page__code">{{ supplier.code }}</td>
                    <td>{{ supplier.name }}</td>
                    <td>{{ supplier.email }}</td>
                    <td>{{ supplier.paymentTermsDays }}d</td>
                    <td>
                      <p-select
                        [options]="currencies()"
                        optionLabel="code"
                        optionValue="code"
                        [placeholder]="baseCurrencyCode() + ' (base)'"
                        [showClear]="true"
                        [ngModel]="supplier.currencyCode"
                        (ngModelChange)="setCurrency(supplier, $event)"
                        [ngModelOptions]="{ standalone: true }"
                        [ariaLabel]="'Invoicing currency of ' + supplier.name"
                      />
                    </td>
                    <td><p-tag [severity]="supplier.isActive ? 'success' : 'secondary'" [value]="supplier.isActive ? 'Active' : 'Inactive'" /></td>
                    <td>
                      <p-tag
                        [severity]="procurementSeverity(supplier.procurementStatus)"
                        [value]="procurementLabel(supplier.procurementStatus)"
                        [title]="supplier.procurementStatusReason ?? ''"
                      />
                    </td>
                    <td>{{ accuracyLabel(supplier.id) }}</td>
                    <td [class.supp-page__over]="supplier.purchaseLimit !== null && supplier.openPayables > supplier.purchaseLimit">
                      {{ supplier.openPayables | number: '1.2-2' }}
                      @if (supplier.purchaseLimit !== null) {
                        / {{ supplier.purchaseLimit | number: '1.2-2' }}
                      } @else {
                        <span class="supp-page__muted">(no limit)</span>
                      }
                    </td>
                    <td class="supp-page__actions-col">
                      @if (supplier.procurementStatus !== 'Approved') {
                        <p-button severity="secondary" [text]="true" label="Approve" (onClick)="approve(supplier)" />
                      }
                      @if (supplier.procurementStatus !== 'OnHold') {
                        <p-button severity="warn" [text]="true" label="Hold" (onClick)="openStatus(supplier, 'OnHold')" />
                      }
                      @if (supplier.procurementStatus !== 'Blacklisted') {
                        <p-button severity="danger" [text]="true" label="Blacklist" (onClick)="openStatus(supplier, 'Blacklisted')" />
                      }
                      <p-button severity="secondary" [text]="true" label="Limit" (onClick)="openLimit(supplier)" />
                      <p-button severity="secondary" [text]="true" [label]="supplier.isActive ? 'Deactivate' : 'Activate'" (onClick)="toggleActive(supplier)" />
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        </div>
      </div>

      <p-dialog
        [header]="statusTarget()?.status === 'Blacklisted' ? 'Blacklist supplier' : 'Put supplier on hold'"
        [modal]="true"
        [visible]="statusTarget() !== null"
        (visibleChange)="!$event && closeStatus()"
        [style]="{ width: '30rem' }"
      >
        @if (statusTarget(); as target) {
          <p class="supp-page__dialog-note">
            {{ target.supplier.name }} will no longer be able to have new invoices raised or payments made until it is approved again.
          </p>
          <label class="supp-page__field">
            <span>Reason <span class="supp-page__required" aria-hidden="true">*</span></span>
            <textarea pInputText rows="3" maxlength="500" [value]="statusReason()" (input)="statusReason.set($any($event.target).value)"></textarea>
          </label>
          <div class="supp-page__form-actions">
            <p-button severity="secondary" [outlined]="true" label="Cancel" (onClick)="closeStatus()" />
            <p-button
              [severity]="target.status === 'Blacklisted' ? 'danger' : 'primary'"
              [label]="target.status === 'Blacklisted' ? 'Blacklist' : 'Put on hold'"
              [disabled]="!statusReason().trim()"
              (onClick)="confirmStatus()"
            />
          </div>
        }
      </p-dialog>

      <p-dialog
        header="Purchase limit"
        [modal]="true"
        [visible]="limitTarget() !== null"
        (visibleChange)="!$event && closeLimit()"
        [style]="{ width: '30rem' }"
      >
        @if (limitTarget(); as supplier) {
          <p class="supp-page__dialog-note">
            The most that may be owed to {{ supplier.name }} at once. An invoice that would take what is owed past it cannot be posted.
            Currently owed: {{ supplier.openPayables | number: '1.2-2' }}. Leave blank for no limit.
          </p>
          <label class="supp-page__field">
            Limit
            <input pInputText type="number" min="0.01" step="0.01" [value]="limitValue()" (input)="limitValue.set($any($event.target).value)" />
          </label>
          <div class="supp-page__form-actions">
            <p-button severity="secondary" [outlined]="true" label="Cancel" (onClick)="closeLimit()" />
            <p-button label="Save" [disabled]="limitValue().trim() !== '' && !(+limitValue() > 0)" (onClick)="confirmLimit()" />
          </div>
        }
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './supplier-list.page.scss',
})
export class SupplierListPage {
  private readonly supplierService = inject(SupplierService);
  private readonly currencyService = inject(CurrencyService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly saveDialogOpen = signal(false);
  protected readonly suppliers = signal<Supplier[]>([]);
  protected readonly currencies = signal<Currency[]>([]);
  protected readonly baseCurrencyCode = computed(() => this.currencies().find((c) => c.isBaseCurrency)?.code ?? '');
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);
  protected readonly accuracy = signal<Record<string, SupplierInvoiceAccuracy>>({});
  protected readonly statusTarget = signal<{ supplier: Supplier; status: SupplierProcurementStatus } | null>(null);
  protected readonly statusReason = signal('');
  protected readonly limitTarget = signal<Supplier | null>(null);
  protected readonly limitValue = signal('');

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    email: [''],
    paymentTermsDays: [30, [Validators.min(0)]],
  });

  constructor() {
    this.loadSuppliers();
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
  }

  /** Only invoices drafted afterwards pick the new currency up; existing ones keep theirs. */
  protected setCurrency(supplier: Supplier, currencyCode: string | null): void {
    this.supplierService.setCurrency(supplier.id, currencyCode).subscribe({
      next: () => {
        this.toastService.success(`${supplier.code} now invoices in ${currencyCode ?? this.baseCurrencyCode()}.`);
        this.loadSuppliers();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to set the currency.'),
    });
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.loadSuppliers();
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.supplierService.create({ ...value, email: value.email || null }, crypto.randomUUID()).subscribe({
      next: () => {
        this.saveDialogOpen.set(false);
        this.toastService.success('Supplier created.');
        this.form.reset({ paymentTermsDays: 30 });
        this.creating.set(false);
        this.loadSuppliers();
      },
      error: () => {
        this.toastService.error('Failed to create supplier.');
        this.creating.set(false);
      },
    });
  }

  protected async toggleActive(supplier: Supplier): Promise<void> {
    const nextActive = !supplier.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: 'Deactivate supplier',
        message: `Deactivate "${supplier.name}"? It will no longer appear in pickers.`,
        confirmLabel: 'Deactivate',
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.supplierService.setActive(supplier.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Supplier activated.' : 'Supplier deactivated.');
        this.loadSuppliers();
      },
      error: () => this.toastService.error('Failed to update supplier status.'),
    });
  }

  protected procurementLabel(status: SupplierProcurementStatus): string {
    return status === 'OnHold' ? 'On hold' : status;
  }

  protected procurementSeverity(status: SupplierProcurementStatus): 'success' | 'warn' | 'danger' {
    return status === 'Approved' ? 'success' : status === 'OnHold' ? 'warn' : 'danger';
  }

  protected accuracyLabel(supplierId: string): string {
    const row = this.accuracy()[supplierId];

    if (!row || row.accuracyPercent === null) {
      return '—';
    }

    return `${row.accuracyPercent}% (${row.cleanMatches}/${row.linked})`;
  }

  protected openStatus(supplier: Supplier, status: SupplierProcurementStatus): void {
    this.statusReason.set('');
    this.statusTarget.set({ supplier, status });
  }

  protected closeStatus(): void {
    this.statusTarget.set(null);
  }

  protected confirmStatus(): void {
    const target = this.statusTarget();
    const reason = this.statusReason().trim();

    if (!target || !reason) {
      return;
    }

    this.applyStatus(target.supplier, target.status, reason, () => this.closeStatus());
  }

  protected openLimit(supplier: Supplier): void {
    this.limitValue.set(supplier.purchaseLimit === null ? '' : String(supplier.purchaseLimit));
    this.limitTarget.set(supplier);
  }

  protected closeLimit(): void {
    this.limitTarget.set(null);
  }

  protected confirmLimit(): void {
    const target = this.limitTarget();

    if (!target) {
      return;
    }

    const raw = this.limitValue().trim();
    const limit = raw === '' ? null : Number(raw);

    this.supplierService.setPurchaseLimit(target.id, limit).subscribe({
      next: () => {
        this.toastService.success(limit === null ? 'Purchase limit removed.' : 'Purchase limit set.');
        this.closeLimit();
        this.loadSuppliers();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected approve(supplier: Supplier): void {
    this.applyStatus(supplier, 'Approved', null);
  }

  private applyStatus(supplier: Supplier, status: SupplierProcurementStatus, reason: string | null, done?: () => void): void {
    this.supplierService.setProcurementStatus(supplier.id, { status, reason }).subscribe({
      next: () => {
        this.toastService.success(status === 'Approved' ? 'Supplier approved.' : `Supplier ${this.procurementLabel(status).toLowerCase()}.`);
        done?.();
        this.loadSuppliers();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  private loadSuppliers(): void {
    this.supplierService.list(this.showInactive()).subscribe((suppliers) => this.suppliers.set(suppliers));
    this.supplierService.invoiceAccuracy().subscribe((rows) =>
      this.accuracy.set(Object.fromEntries(rows.map((row) => [row.supplierId, row]))),
    );
  }
}
