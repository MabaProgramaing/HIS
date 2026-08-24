import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ItemService } from '../items/item.service';
import { Item } from '../items/item.models';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import { InventoryTransaction, InventoryTransactionType } from './ledger.models';
import { LedgerService } from './ledger.service';

const TRANSACTION_TYPES: InventoryTransactionType[] = [
  'OpeningBalance',
  'Receipt',
  'Issue',
  'PositiveAdjustment',
  'NegativeAdjustment',
];

@Component({
  selector: 'his-inventory-ledger-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    DatePipe,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="ledger-page">
        <h1>Stock &amp; Ledger</h1>

        <div class="ledger-page__selectors">
          <label class="ledger-page__field" for="ledger-item-select">
            Item
            <p-select
              inputId="ledger-item-select"
              [formControl]="itemControl"
              [options]="items()"
              optionLabel="code"
              optionValue="id"
              placeholder="Select item..."
              (onChange)="onSelectionChange()"
            >
              <ng-template #selectedItem let-selected>
                {{ itemLabel(selected) }}
              </ng-template>
              <ng-template #item let-option>
                {{ itemLabel(option) }}
              </ng-template>
            </p-select>
          </label>

          <label class="ledger-page__field" for="ledger-warehouse-select">
            Warehouse
            <p-select
              inputId="ledger-warehouse-select"
              [formControl]="warehouseControl"
              [options]="warehouses()"
              optionLabel="code"
              optionValue="id"
              placeholder="Select warehouse..."
              (onChange)="onSelectionChange()"
            >
              <ng-template #selectedItem let-selected>
                {{ warehouseLabel(selected) }}
              </ng-template>
              <ng-template #item let-option>
                {{ warehouseLabel(option) }}
              </ng-template>
            </p-select>
          </label>
        </div>

        @if (itemControl.value && warehouseControl.value) {
          <p-card>
            <span class="ledger-page__balance-label">On hand</span>
            <span class="ledger-page__balance-value">{{ balance() ?? '—' }}</span>
          </p-card>

          <p-card header="Post Transaction">
            <form [formGroup]="postForm" (ngSubmit)="postTransaction()" class="ledger-page__post-form">
              <label class="ledger-page__field" for="ledger-post-type">
                Type
                <p-select inputId="ledger-post-type" formControlName="type" [options]="transactionTypes" />
              </label>

              <label class="ledger-page__field">
                Quantity
                <input pInputText type="number" formControlName="quantity" />
              </label>
              <label class="ledger-page__field">
                Reference Number
                <input pInputText formControlName="referenceNumber" />
              </label>
              <label class="ledger-page__field">
                Reason Code
                <input pInputText formControlName="reasonCode" />
              </label>

              <p-button type="submit" [loading]="posting()" [disabled]="postForm.invalid" label="Post Transaction" />
            </form>
          </p-card>

          <p-table [value]="transactions()" [loading]="loadingTransactions()" dataKey="id">
            <ng-template #header>
              <tr>
                <th>Date</th>
                <th>Type</th>
                <th>Quantity</th>
                <th>Reference</th>
                <th>Reason</th>
                <th>By</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-transaction>
              <tr>
                <td>{{ transaction.createdAt | date: 'short' }}</td>
                <td>{{ transaction.type }}</td>
                <td>{{ transaction.quantity }}</td>
                <td>{{ transaction.referenceNumber || '—' }}</td>
                <td>{{ transaction.reasonCode || '—' }}</td>
                <td>{{ transaction.createdBy || '—' }}</td>
                <td>
                  @if (transaction.reversalOfTransactionId) {
                    <p-tag severity="info" value="Reversal" />
                  } @else if (reversingTransactionId() === transaction.id) {
                    <div class="ledger-page__reverse-inline">
                      <input pInputText placeholder="Reason" [formControl]="reverseReasonControl" />
                      <p-button
                        severity="danger"
                        [loading]="reversing()"
                        [disabled]="reverseReasonControl.invalid"
                        label="Confirm"
                        (onClick)="confirmReversal(transaction.id, itemControl.value!, warehouseControl.value!)"
                      />
                      <p-button severity="secondary" [text]="true" label="Cancel" (onClick)="cancelReversal()" />
                    </div>
                  } @else {
                    <p-button severity="secondary" [text]="true" label="Reverse" (onClick)="startReversal(transaction.id)" />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">
                  <div class="ledger-page__empty">
                    <i class="pi pi-history ledger-page__empty-icon" aria-hidden="true"></i>
                    <p class="ledger-page__empty-title">No transactions yet</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './ledger.page.scss',
})
export class LedgerPage {
  private readonly itemService = inject(ItemService);
  private readonly warehouseService = inject(WarehouseService);
  private readonly ledgerService = inject(LedgerService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly transactionTypes = TRANSACTION_TYPES;

  protected readonly items = signal<Item[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly balance = signal<number | null>(null);
  protected readonly transactions = signal<InventoryTransaction[]>([]);
  protected readonly loadingTransactions = signal(false);
  protected readonly posting = signal(false);
  protected readonly reversing = signal(false);
  protected readonly reversingTransactionId = signal<string | null>(null);

  protected readonly itemControl = this.formBuilder.control<string | null>(null);
  protected readonly warehouseControl = this.formBuilder.control<string | null>(null);
  protected readonly reverseReasonControl = this.formBuilder.nonNullable.control('', Validators.required);

  protected readonly postForm = this.formBuilder.nonNullable.group({
    type: ['Receipt' as InventoryTransactionType, Validators.required],
    quantity: [0, [Validators.required, Validators.min(0.0001)]],
    referenceNumber: [''],
    reasonCode: [''],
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

  protected onSelectionChange(): void {
    const itemId = this.itemControl.value;
    const warehouseId = this.warehouseControl.value;

    if (!itemId || !warehouseId) {
      return;
    }

    this.refresh(itemId, warehouseId);
  }

  protected postTransaction(): void {
    const itemId = this.itemControl.value;
    const warehouseId = this.warehouseControl.value;

    if (this.postForm.invalid || !itemId || !warehouseId) {
      return;
    }

    const value = this.postForm.getRawValue();
    this.posting.set(true);

    this.ledgerService
      .postTransaction(
        {
          type: value.type,
          itemId,
          warehouseId,
          quantity: value.quantity,
          locationId: null,
          referenceNumber: value.referenceNumber || null,
          reasonCode: value.reasonCode || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Transaction posted.');
          this.postForm.reset({ type: 'Receipt', quantity: 0, referenceNumber: '', reasonCode: '' });
          this.posting.set(false);
          this.refresh(itemId, warehouseId);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? 'Failed to post transaction.');
          this.posting.set(false);
        },
      });
  }

  protected startReversal(transactionId: string): void {
    this.reverseReasonControl.reset('');
    this.reversingTransactionId.set(transactionId);
  }

  protected cancelReversal(): void {
    this.reversingTransactionId.set(null);
  }

  protected confirmReversal(transactionId: string, itemId: string, warehouseId: string): void {
    if (this.reverseReasonControl.invalid) {
      return;
    }

    this.reversing.set(true);

    this.ledgerService.reverseTransaction(transactionId, this.reverseReasonControl.value, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success('Transaction reversed.');
        this.reversing.set(false);
        this.reversingTransactionId.set(null);
        this.refresh(itemId, warehouseId);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? 'Failed to reverse transaction.');
        this.reversing.set(false);
      },
    });
  }

  private refresh(itemId: string, warehouseId: string): void {
    this.ledgerService.getBalance(itemId, warehouseId).subscribe((balance) => this.balance.set(balance.quantityOnHand));

    this.loadingTransactions.set(true);

    this.ledgerService.listTransactions(itemId, warehouseId, null).subscribe({
      next: (page) => {
        this.transactions.set([...page.items]);
        this.loadingTransactions.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load transactions.');
        this.loadingTransactions.set(false);
      },
    });
  }
}
