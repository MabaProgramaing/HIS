import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type AppError, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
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
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CheckboxModule,
    DecimalPipe,
    DialogModule,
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

      <div class="supp-page">
        <p-dialog [header]="'suppliers.newSupplier' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form class="supp-page__form" (ngSubmit)="save()">
            <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
            <div class="supp-page__form-actions">
              <p-button type="submit" [loading]="creating()" [disabled]="!formState.valid()" [label]="'suppliers.addSupplier' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="suppliers()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'suppliers.title' | translate"
          [description]="'suppliers.subtitle' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="showInactive.set(false); loadSuppliers()"
          [rowActions]="rowActions()"
        >
          <p-button toolbar-actions [label]="'suppliers.newSupplier' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
          <ng-template glFilters>
            <label class="supp-page__toggle" for="supp-show-inactive">
              <p-checkbox inputId="supp-show-inactive" [ngModel]="showInactive()" (ngModelChange)="showInactive.set($event); loadSuppliers()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
              {{ 'common.showInactive' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="currency" let-supplier>
            <p-select
              [options]="currencies()"
              optionLabel="code"
              optionValue="code"
              [placeholder]="'suppliers.baseCurrency' | translate: { code: baseCurrencyCode() }"
              [showClear]="true"
              [ngModel]="supplier.currencyCode"
              (ngModelChange)="setCurrency(supplier, $event)"
              [ngModelOptions]="{ standalone: true }"
              [ariaLabel]="'suppliers.invoicingCurrencyOf' | translate: { name: supplier.name }"
            />
          </ng-template>
          <ng-template glCell="status" let-supplier>
            <p-tag [severity]="supplier.isActive ? 'success' : 'secondary'" [value]="(supplier.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
          <ng-template glCell="procurement" let-supplier>
            <p-tag
              [severity]="procurementSeverity(supplier.procurementStatus)"
              [value]="('suppliers.procurementStatus.' + supplier.procurementStatus) | translate"
              [title]="supplier.procurementStatusReason ?? ''"
            />
          </ng-template>
          <ng-template glCell="owedLimit" let-supplier>
            <span [class.supp-page__over]="supplier.purchaseLimit !== null && supplier.openPayables > supplier.purchaseLimit">
              {{ supplier.openPayables | number: '1.2-2' }}
              @if (supplier.purchaseLimit !== null) {
                / {{ supplier.purchaseLimit | number: '1.2-2' }}
              } @else {
                <span class="supp-page__muted">{{ 'suppliers.noLimitParen' | translate }}</span>
              }
            </span>
          </ng-template>
        </gl-data-table>
      </div>

      <p-dialog
        [header]="(statusTarget()?.status === 'Blacklisted' ? 'suppliers.dialog.blacklistTitle' : 'suppliers.dialog.holdTitle') | translate"
        [modal]="true"
        [visible]="statusTarget() !== null"
        (visibleChange)="!$event && closeStatus()"
        [style]="{ width: '30rem' }"
      >
        @if (statusTarget(); as target) {
          <p class="supp-page__dialog-note">
            {{ 'suppliers.dialog.statusNote' | translate: { name: target.supplier.name } }}
          </p>
          <label class="supp-page__field">
            <span>{{ 'suppliers.dialog.reason' | translate }} <span class="supp-page__required" aria-hidden="true">*</span></span>
            <textarea pInputText rows="3" maxlength="500" [value]="statusReason()" (input)="statusReason.set($any($event.target).value)"></textarea>
          </label>
          <div class="supp-page__form-actions">
            <p-button severity="secondary" [outlined]="true" [label]="'common.cancel' | translate" (onClick)="closeStatus()" />
            <p-button
              [severity]="target.status === 'Blacklisted' ? 'danger' : 'primary'"
              [label]="(target.status === 'Blacklisted' ? 'suppliers.blacklist' : 'suppliers.dialog.putOnHold') | translate"
              [disabled]="!statusReason().trim()"
              (onClick)="confirmStatus()"
            />
          </div>
        }
      </p-dialog>

      <p-dialog
        [header]="'suppliers.dialog.limitTitle' | translate"
        [modal]="true"
        [visible]="limitTarget() !== null"
        (visibleChange)="!$event && closeLimit()"
        [style]="{ width: '30rem' }"
      >
        @if (limitTarget(); as supplier) {
          <p class="supp-page__dialog-note">
            {{ 'suppliers.dialog.limitNote' | translate: { name: supplier.name, owed: (supplier.openPayables | number: '1.2-2') } }}
          </p>
          <label class="supp-page__field">
            {{ 'suppliers.limit' | translate }}
            <input pInputText type="number" min="0.01" step="0.01" [value]="limitValue()" (input)="limitValue.set($any($event.target).value)" />
          </label>
          <div class="supp-page__form-actions">
            <p-button severity="secondary" [outlined]="true" [label]="'common.cancel' | translate" (onClick)="closeLimit()" />
            <p-button [label]="'common.save' | translate" [disabled]="limitValue().trim() !== '' && !(+limitValue() > 0)" (onClick)="confirmLimit()" />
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
  private readonly translate = inject(TranslateService);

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

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'email', fieldType: 'text', props: { type: 'email' } },
    { key: 'paymentTermsDays', fieldType: 'number', validators: [Validators.min(0)] },
  ];

  protected readonly form = buildFormGroup({ id: 'supplier', fields: SupplierListPage.FIELDS }, { paymentTermsDays: 30 });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'supplier',
      fields: [
        { ...SupplierListPage.FIELDS[0], label: this.translate.instant('common.code') },
        { ...SupplierListPage.FIELDS[1], label: this.translate.instant('common.name') },
        { ...SupplierListPage.FIELDS[2], label: this.translate.instant('suppliers.email') },
        { ...SupplierListPage.FIELDS[3], label: this.translate.instant('suppliers.paymentTermsDays') },
      ],
    };
  });

  protected readonly activeFilterSummary = computed(() => (this.showInactive() ? [this.translate.instant('common.showInactive')] : []));

  protected readonly columns = computed<DataTableColumn<Supplier>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'email', header: this.translate.instant('suppliers.email'), cell: (row) => row.email },
      { key: 'terms', header: this.translate.instant('suppliers.col.terms'), cell: (row) => this.translate.instant('suppliers.termsDays', { days: row.paymentTermsDays }) },
      { key: 'currency', header: this.translate.instant('common.currency'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'procurement', header: this.translate.instant('suppliers.col.procurement'), exportable: false },
      { key: 'invoiceAccuracy', header: this.translate.instant('suppliers.col.invoiceAccuracy'), cell: (row) => this.accuracyLabel(row.id) },
      { key: 'owedLimit', header: this.translate.instant('suppliers.col.owedLimit'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<Supplier>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-check',
        label: this.translate.instant('common.approve'),
        visible: (row) => row.procurementStatus !== 'Approved',
        onClick: (row) => this.approve(row),
      },
      {
        icon: 'pi pi-pause',
        label: this.translate.instant('suppliers.hold'),
        severity: 'warn',
        visible: (row) => row.procurementStatus !== 'OnHold',
        onClick: (row) => this.openStatus(row, 'OnHold'),
      },
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('suppliers.blacklist'),
        severity: 'danger',
        visible: (row) => row.procurementStatus !== 'Blacklisted',
        onClick: (row) => this.openStatus(row, 'Blacklisted'),
      },
      {
        icon: 'pi pi-wallet',
        label: this.translate.instant('suppliers.limit'),
        onClick: (row) => this.openLimit(row),
      },
      {
        icon: 'pi pi-sync',
        label: this.translate.instant('common.activate'),
        visible: (row) => !row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
      {
        icon: 'pi pi-times',
        label: this.translate.instant('common.deactivate'),
        severity: 'secondary',
        visible: (row) => row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
    ];
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.loadSuppliers();
    this.currencyService.list(false).subscribe((currencies) => this.currencies.set(currencies));
  }

  /** Only invoices drafted afterwards pick the new currency up; existing ones keep theirs. */
  protected setCurrency(supplier: Supplier, currencyCode: string | null): void {
    this.supplierService.setCurrency(supplier.id, currencyCode).subscribe({
      next: () => {
        this.toastService.success(
          this.translate.instant('suppliers.toast.currencySet', { code: supplier.code, currency: currencyCode ?? this.baseCurrencyCode() }),
        );
        this.loadSuppliers();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('suppliers.toast.currencyFailed')),
    });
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
        this.toastService.success(this.translate.instant('suppliers.toast.created'));
        this.form.reset({ paymentTermsDays: 30 });
        this.creating.set(false);
        this.loadSuppliers();
      },
      error: () => {
        this.toastService.error(this.translate.instant('suppliers.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected async toggleActive(supplier: Supplier): Promise<void> {
    const nextActive = !supplier.isActive;

    if (!nextActive) {
      const confirmed = await this.confirmDialogService.confirm({
        title: this.translate.instant('suppliers.confirmDeactivate.title'),
        message: this.translate.instant('suppliers.confirmDeactivate.message', { name: supplier.name }),
        confirmLabel: this.translate.instant('common.deactivate'),
        variant: 'danger',
      });

      if (!confirmed) {
        return;
      }
    }

    this.supplierService.setActive(supplier.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'suppliers.toast.activated' : 'suppliers.toast.deactivated'));
        this.loadSuppliers();
      },
      error: () => this.toastService.error(this.translate.instant('suppliers.toast.statusFailed')),
    });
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
        this.toastService.success(this.translate.instant(limit === null ? 'suppliers.toast.limitRemoved' : 'suppliers.toast.limitSet'));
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
        this.toastService.success(this.translate.instant(`suppliers.toast.status.${status}`));
        done?.();
        this.loadSuppliers();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  protected loadSuppliers(): void {
    this.supplierService.list(this.showInactive()).subscribe((suppliers) => this.suppliers.set(suppliers));
    this.supplierService.invoiceAccuracy().subscribe((rows) =>
      this.accuracy.set(Object.fromEntries(rows.map((row) => [row.supplierId, row]))),
    );
  }
}
