import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { Item } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { LedgerService } from '../ledger/ledger.service';

/**
 * A purpose-built alternative to the generic "Post Transaction" dialog on the Stock & Ledger page,
 * specifically for issuing stock out to a department/requester. Posts through the same
 * PostInventoryTransactionCommand (Type hardcoded to 'Issue') -- there is no separate issue command,
 * since the generic command already carries every field an issue needs. What's different here is the
 * UX: item/warehouse/quantity plus "Issued To" and "Reason" framed for a store-keeper's actual task
 * instead of a generic reason-code form, with the current on-hand balance shown inline before submit.
 */
@Component({
  selector: 'his-inventory-issue-stock-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    ReactiveFormsModule,
    InventoryNavComponent,
    ButtonModule,
    InputTextModule,
    SelectModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="issue-stock-form">
        <header class="issue-stock-form__header">
          <div>
            <h1>Issue Stock</h1>
            <p class="issue-stock-form__subtitle">
              Record stock given out to a department or requester. Posts immediately -- there is no
              approval step.
            </p>
          </div>
          <a class="issue-stock-form__back" routerLink="/issues">
            <i class="pi pi-arrow-left" aria-hidden="true"></i>
            Back to Issues
          </a>
        </header>

        <form [formGroup]="form" (ngSubmit)="submit()" class="issue-stock-form__card">
          <label class="issue-stock-form__field" for="issue-item-select">
            <span class="issue-stock-form__label">Item <span class="issue-stock-form__required" aria-hidden="true">*</span></span>
            <p-select
              inputId="issue-item-select"
              [formControl]="form.controls.itemId"
              [options]="items()"
              optionLabel="code"
              optionValue="id"
              filter="true"
              filterBy="code,name"
              placeholder="Search item by code or name..."
              (onChange)="onItemOrWarehouseChange()"
            >
              <ng-template #selectedItem let-selected>{{ itemLabel(selected) }}</ng-template>
              <ng-template #item let-option>{{ itemLabel(option) }}</ng-template>
            </p-select>
          </label>

          <label class="issue-stock-form__field" for="issue-warehouse-select">
            <span class="issue-stock-form__label">
              From Warehouse <span class="issue-stock-form__required" aria-hidden="true">*</span>
            </span>
            <p-select
              inputId="issue-warehouse-select"
              [formControl]="form.controls.warehouseId"
              [options]="warehouses()"
              optionLabel="code"
              optionValue="id"
              filter="true"
              filterBy="code,name"
              placeholder="Select warehouse..."
              (onChange)="onItemOrWarehouseChange()"
            >
              <ng-template #selectedItem let-selected>{{ warehouseLabel(selected) }}</ng-template>
              <ng-template #item let-option>{{ warehouseLabel(option) }}</ng-template>
            </p-select>
          </label>

          @if (balance() !== null) {
            <p class="issue-stock-form__balance">
              <i class="pi pi-box" aria-hidden="true"></i>
              {{ balance() }} currently on hand
            </p>
          }

          <label class="issue-stock-form__field">
            <span class="issue-stock-form__label">Quantity <span class="issue-stock-form__required" aria-hidden="true">*</span></span>
            <input pInputText type="number" [formControl]="form.controls.quantity" min="0.0001" step="any" />
          </label>

          <label class="issue-stock-form__field">
            <span class="issue-stock-form__label">
              Issued To <span class="issue-stock-form__required" aria-hidden="true">*</span>
            </span>
            <input
              pInputText
              [formControl]="form.controls.issuedTo"
              placeholder="Department, ward, or requester name..."
            />
          </label>

          <label class="issue-stock-form__field">
            <span class="issue-stock-form__label">Reason</span>
            <input pInputText [formControl]="form.controls.reasonCode" placeholder="Why this stock is being issued (optional)..." />
          </label>

          <div class="issue-stock-form__actions">
            <p-button type="button" severity="secondary" [text]="true" label="Cancel" routerLink="/issues" [disabled]="posting()" />
            <p-button type="submit" label="Issue Stock" icon="pi pi-arrow-up-right" [loading]="posting()" [disabled]="form.invalid" />
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './issue-stock-form.page.scss',
})
export class IssueStockFormPage {
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly ledgerService = inject(LedgerService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);

  protected readonly items = signal<Item[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly balance = signal<number | null>(null);
  protected readonly posting = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    itemId: this.formBuilder.control<string | null>(null, Validators.required),
    warehouseId: this.formBuilder.control<string | null>(null, Validators.required),
    quantity: [0, [Validators.required, Validators.min(0.0001)]],
    issuedTo: ['', Validators.required],
    reasonCode: [''],
  });

  protected readonly selectedItem = computed(() => {
    const itemId = this.form.controls.itemId.value;
    return this.items().find((item) => item.id === itemId) ?? null;
  });

  constructor() {
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set(warehouses));
  }

  protected itemLabel(item: Item | undefined): string {
    return item ? `${item.code} — ${item.name}` : '';
  }

  protected warehouseLabel(warehouse: Warehouse | undefined): string {
    return warehouse ? `${warehouse.code} — ${warehouse.name}` : '';
  }

  protected onItemOrWarehouseChange(): void {
    const itemId = this.form.controls.itemId.value;
    const warehouseId = this.form.controls.warehouseId.value;

    if (!itemId || !warehouseId) {
      this.balance.set(null);
      return;
    }

    this.ledgerService.getBalance(itemId, warehouseId).subscribe((balance) => this.balance.set(balance.quantityOnHand));
  }

  protected submit(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    const itemId = value.itemId;
    const warehouseId = value.warehouseId;

    if (!itemId || !warehouseId) {
      return;
    }

    this.posting.set(true);

    this.ledgerService
      .postTransaction(
        {
          type: 'Issue',
          itemId,
          warehouseId,
          quantity: value.quantity,
          locationId: null,
          referenceNumber: value.issuedTo,
          reasonCode: value.reasonCode || null,
          lotNumber: null,
          expiryDate: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Stock issued.');
          this.posting.set(false);
          this.router.navigate(['/issues']);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? 'Failed to issue stock.');
          this.posting.set(false);
        },
      });
  }
}
