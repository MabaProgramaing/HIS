import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, InventoryNavComponent, DatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="ledger-page">
        <h1>Stock &amp; Ledger</h1>

        <div class="ledger-page__selectors">
          <label class="ledger-page__field">
            Item
            <select [formControl]="itemControl" (change)="onSelectionChange()">
              <option [ngValue]="null">Select item...</option>
              @for (item of items(); track item.id) {
                <option [ngValue]="item.id">{{ item.code }} — {{ item.name }}</option>
              }
            </select>
          </label>

          <label class="ledger-page__field">
            Warehouse
            <select [formControl]="warehouseControl" (change)="onSelectionChange()">
              <option [ngValue]="null">Select warehouse...</option>
              @for (warehouse of warehouses(); track warehouse.id) {
                <option [ngValue]="warehouse.id">{{ warehouse.code }} — {{ warehouse.name }}</option>
              }
            </select>
          </label>
        </div>

        @if (itemControl.value && warehouseControl.value) {
          <section class="ledger-page__balance">
            <strong>On hand:</strong> {{ balance() ?? '—' }}
          </section>

          <form [formGroup]="postForm" (ngSubmit)="postTransaction()" class="ledger-page__post-form">
            <label class="ledger-page__field">
              Type
              <select formControlName="type">
                @for (type of transactionTypes; track type) {
                  <option [value]="type">{{ type }}</option>
                }
              </select>
            </label>

            <gl-input label="Quantity" type="number" formControlName="quantity" />
            <gl-input label="Reference Number" formControlName="referenceNumber" />
            <gl-input label="Reason Code" formControlName="reasonCode" />

            <gl-button [loading]="posting()" [disabled]="postForm.invalid">Post Transaction</gl-button>
          </form>

          <table class="ledger-page__table">
            <thead>
              <tr>
                <th>Date</th>
                <th>Type</th>
                <th>Quantity</th>
                <th>Reference</th>
                <th>Reason</th>
                <th>By</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @if (loadingTransactions()) {
                <tr><td colspan="7">Loading...</td></tr>
              } @else if (transactions().length === 0) {
                <tr><td colspan="7">No transactions yet.</td></tr>
              } @else {
                @for (transaction of transactions(); track transaction.id) {
                  <tr>
                    <td>{{ transaction.createdAt | date: 'short' }}</td>
                    <td>{{ transaction.type }}</td>
                    <td>{{ transaction.quantity }}</td>
                    <td>{{ transaction.referenceNumber || '—' }}</td>
                    <td>{{ transaction.reasonCode || '—' }}</td>
                    <td>{{ transaction.createdBy || '—' }}</td>
                    <td>
                      @if (transaction.reversalOfTransactionId) {
                        <span class="ledger-page__reversal-badge">reversal</span>
                      } @else if (reversingTransactionId() === transaction.id) {
                        <div class="ledger-page__reverse-inline">
                          <gl-input label="" placeholder="Reason" [formControl]="reverseReasonControl" />
                          <gl-button
                            variant="danger"
                            [loading]="reversing()"
                            [disabled]="reverseReasonControl.invalid"
                            (pressed)="confirmReversal(transaction.id, itemControl.value!, warehouseControl.value!)"
                          >
                            Confirm
                          </gl-button>
                          <gl-button variant="secondary" (pressed)="cancelReversal()">Cancel</gl-button>
                        </div>
                      } @else {
                        <gl-button variant="ghost" (pressed)="startReversal(transaction.id)">Reverse</gl-button>
                      }
                    </td>
                  </tr>
                }
              }
            </tbody>
          </table>
        }
      </div>
    </gl-app-shell-layout>
  `,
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
