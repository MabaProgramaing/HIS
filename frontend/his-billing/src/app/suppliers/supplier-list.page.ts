import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ConfirmDialogService, ToastService, type AppError } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="supp-page">
        <header class="supp-page__header">
          <div>
            <h1>{{ 'suppliers.title' | translate }}</h1>
            <p class="supp-page__subtitle">{{ 'suppliers.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'suppliers.newSupplier' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <div class="supp-page__grid">
          <p-dialog [header]="'suppliers.newSupplier' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="supp-page__form">
              <label class="supp-page__field">
                {{ 'common.code' | translate }} <span class="supp-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="supp-page__field">
                {{ 'common.name' | translate }} <span class="supp-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="supp-page__field">
                {{ 'suppliers.email' | translate }}
                <input pInputText type="email" formControlName="email" />
              </label>
              <label class="supp-page__field">
                {{ 'suppliers.paymentTermsDays' | translate }}
                <input pInputText type="number" min="0" formControlName="paymentTermsDays" />
              </label>
              <div class="supp-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" [label]="'suppliers.addSupplier' | translate" />
              </div>
            </form>
          </p-dialog>

          <p-card>
            <ng-template #header>
              <div class="supp-page__card-header">
                <span class="supp-page__card-title">{{ 'suppliers.title' | translate }}</span>
                <label class="supp-page__toggle" for="supp-show-inactive">
                  <p-checkbox inputId="supp-show-inactive" [ngModel]="showInactive()" (ngModelChange)="toggleShowInactive()" [binary]="true" [ngModelOptions]="{ standalone: true }" />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>
            </ng-template>

            @if (suppliers().length === 0) {
              <div class="supp-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
                <p class="billing-empty__title">{{ 'suppliers.empty' | translate }}</p>
                <p class="billing-empty__subtitle">{{ 'suppliers.emptyHint' | translate }}</p>
              </div>
            } @else {
              <p-table [value]="suppliers()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.code' | translate }}</th>
                    <th>{{ 'common.name' | translate }}</th>
                    <th>{{ 'suppliers.email' | translate }}</th>
                    <th>{{ 'suppliers.col.terms' | translate }}</th>
                    <th>{{ 'common.currency' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th>{{ 'suppliers.col.procurement' | translate }}</th>
                    <th>{{ 'suppliers.col.invoiceAccuracy' | translate }}</th>
                    <th>{{ 'suppliers.col.owedLimit' | translate }}</th>
                    <th class="supp-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-supplier>
                  <tr>
                    <td class="supp-page__code">{{ supplier.code }}</td>
                    <td>{{ supplier.name }}</td>
                    <td>{{ supplier.email }}</td>
                    <td>{{ 'suppliers.termsDays' | translate: { days: supplier.paymentTermsDays } }}</td>
                    <td>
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
                    </td>
                    <td><p-tag [severity]="supplier.isActive ? 'success' : 'secondary'" [value]="(supplier.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td>
                      <p-tag
                        [severity]="procurementSeverity(supplier.procurementStatus)"
                        [value]="('suppliers.procurementStatus.' + supplier.procurementStatus) | translate"
                        [title]="supplier.procurementStatusReason ?? ''"
                      />
                    </td>
                    <td>{{ accuracyLabel(supplier.id) }}</td>
                    <td [class.supp-page__over]="supplier.purchaseLimit !== null && supplier.openPayables > supplier.purchaseLimit">
                      {{ supplier.openPayables | number: '1.2-2' }}
                      @if (supplier.purchaseLimit !== null) {
                        / {{ supplier.purchaseLimit | number: '1.2-2' }}
                      } @else {
                        <span class="supp-page__muted">{{ 'suppliers.noLimitParen' | translate }}</span>
                      }
                    </td>
                    <td class="supp-page__actions-col">
                      @if (supplier.procurementStatus !== 'Approved') {
                        <p-button severity="secondary" [text]="true" [label]="'common.approve' | translate" (onClick)="approve(supplier)" />
                      }
                      @if (supplier.procurementStatus !== 'OnHold') {
                        <p-button severity="warn" [text]="true" [label]="'suppliers.hold' | translate" (onClick)="openStatus(supplier, 'OnHold')" />
                      }
                      @if (supplier.procurementStatus !== 'Blacklisted') {
                        <p-button severity="danger" [text]="true" [label]="'suppliers.blacklist' | translate" (onClick)="openStatus(supplier, 'Blacklisted')" />
                      }
                      <p-button severity="secondary" [text]="true" [label]="'suppliers.limit' | translate" (onClick)="openLimit(supplier)" />
                      <p-button severity="secondary" [text]="true" [label]="(supplier.isActive ? 'common.deactivate' : 'common.activate') | translate" (onClick)="toggleActive(supplier)" />
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        </div>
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
  private readonly formBuilder = inject(FormBuilder);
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
        this.toastService.success(
          this.translate.instant('suppliers.toast.currencySet', { code: supplier.code, currency: currencyCode ?? this.baseCurrencyCode() }),
        );
        this.loadSuppliers();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('suppliers.toast.currencyFailed')),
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

  private loadSuppliers(): void {
    this.supplierService.list(this.showInactive()).subscribe((suppliers) => this.suppliers.set(suppliers));
    this.supplierService.invoiceAccuracy().subscribe((rows) =>
      this.accuracy.set(Object.fromEntries(rows.map((row) => [row.supplierId, row]))),
    );
  }
}
