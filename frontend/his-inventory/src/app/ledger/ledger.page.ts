import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { DatePipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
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

const TRANSACTION_DIRECTION: Record<InventoryTransactionType, 'Inbound' | 'Outbound'> = {
  OpeningBalance: 'Inbound',
  Receipt: 'Inbound',
  PositiveAdjustment: 'Inbound',
  TransferIn: 'Inbound',
  Issue: 'Outbound',
  NegativeAdjustment: 'Outbound',
  TransferOut: 'Outbound',
};

// Soft pill badge tone per transaction type -- distinct from plain Inbound/Outbound severity so a
// Transfer reads differently from a Receipt/Issue at a glance, matching the spec's "Inbound Receipt,
// Outbound Issue, Transfer" grouping while keeping every real backend type distinguishable.
const TRANSACTION_BADGE: Record<InventoryTransactionType, 'success' | 'danger' | 'info' | 'warning'> = {
  OpeningBalance: 'info',
  Receipt: 'success',
  PositiveAdjustment: 'success',
  TransferIn: 'info',
  Issue: 'danger',
  NegativeAdjustment: 'danger',
  TransferOut: 'warning',
};

const TRANSACTION_LABEL: Record<InventoryTransactionType, string> = {
  OpeningBalance: 'Opening Balance',
  Receipt: 'Inbound Receipt',
  Issue: 'Outbound Issue',
  PositiveAdjustment: 'Positive Adjustment',
  NegativeAdjustment: 'Negative Adjustment',
  TransferIn: 'Transfer In',
  TransferOut: 'Transfer Out',
};

@Component({
  selector: 'his-inventory-ledger-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    DatePipe,
    ButtonModule,
    CardModule,
    DatePickerModule,
    DialogModule,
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
        <header class="ledger-page__header">
          <div>
            <h1>Stock &amp; Ledger</h1>
            <p class="ledger-page__subtitle">
              Post and reverse inventory transactions, and review the movement history for a specific item and warehouse.
            </p>
          </div>
        </header>

        <section class="ledger-page__filter-card" aria-label="Item and warehouse filters">
          <div class="ledger-page__filter-grid">
            <label class="ledger-page__field" for="ledger-item-select">
              <span class="ledger-page__field-label"><i class="pi pi-box" aria-hidden="true"></i> Item</span>
              <p-select
                inputId="ledger-item-select"
                [formControl]="itemControl"
                [options]="items()"
                optionLabel="code"
                optionValue="id"
                filter="true"
                filterBy="code,name"
                placeholder="Search item by code or name..."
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
              <span class="ledger-page__field-label"><i class="pi pi-building" aria-hidden="true"></i> Warehouse</span>
              <p-select
                inputId="ledger-warehouse-select"
                [formControl]="warehouseControl"
                [options]="warehouses()"
                optionLabel="code"
                optionValue="id"
                filter="true"
                filterBy="code,name"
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
        </section>

        @if (itemControl.value && warehouseControl.value) {
          <div class="inventory-kpi-grid">
            <div class="inventory-kpi-card inventory-kpi-card--success">
              <span class="inventory-kpi-card__label">
                <span class="inventory-kpi-card__icon"><i class="pi pi-box" aria-hidden="true"></i></span>
                On-Hand Stock
              </span>
              <span class="inventory-kpi-card__value">{{ balance() ?? '—' }}</span>
            </div>
            <div class="inventory-kpi-card">
              <span class="inventory-kpi-card__label">
                <span class="inventory-kpi-card__icon"><i class="pi pi-history" aria-hidden="true"></i></span>
                Transactions Shown
              </span>
              <span class="inventory-kpi-card__value">{{ transactions().length }}</span>
            </div>
            <div class="inventory-kpi-card">
              <span class="inventory-kpi-card__label">
                <span class="inventory-kpi-card__icon"><i class="pi pi-clock" aria-hidden="true"></i></span>
                Last Movement
              </span>
              <span class="inventory-kpi-card__value ledger-page__kpi-date">{{ lastMovementLabel() }}</span>
            </div>
          </div>

          <div class="ledger-page__toolbar">
            @if (permissionService.hasPermission('inventory:ledger:write')) {
              <p-button icon="pi pi-plus" label="Post Transaction" (onClick)="postDialogVisible.set(true)" />
              <p-button
                severity="secondary"
                [outlined]="true"
                icon="pi pi-history"
                label="Reverse Entry"
                [disabled]="!lastReversibleTransactionId()"
                (onClick)="startReversal(lastReversibleTransactionId()!)"
              />
            }
            <p-button
              severity="secondary"
              [outlined]="true"
              icon="pi pi-download"
              label="Export Ledger"
              [disabled]="transactionRows().length === 0"
              (onClick)="exportLedgerCsv()"
            />
          </div>

          <div class="ledger-page__card">
            <div class="ledger-page__card-header">
              <span class="ledger-page__card-title">Transaction History</span>
            </div>

            <p-table [value]="transactionRows()" [loading]="loadingTransactions()" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>Date &amp; Time</th>
                  <th>Transaction Type</th>
                  <th>Reference #</th>
                  <th class="ledger-page__qty-col">Quantity</th>
                  <th class="ledger-page__qty-col">Balance After</th>
                  <th>Executed By</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr>
                  <td>{{ row.transaction.createdAt | date: 'medium' }}</td>
                  <td>
                    <span class="inventory-badge" [class]="'inventory-badge--' + badgeTone(row.transaction.type)">
                      {{ typeLabel(row.transaction.type) }}
                    </span>
                  </td>
                  <td style="display: flex; align-items: center; gap: var(--gl-space-2)">
                    <span>{{ row.transaction.referenceNumber || row.transaction.reasonCode || '—' }}</span>
                    @if (permissionService.hasPermission('inventory:ledger:write')) {
                      <p-button
                        severity="secondary"
                        [text]="true"
                        icon="pi pi-pencil"
                        ariaLabel="Correct reference"
                        (onClick)="startCorrectReference(row.transaction)"
                      />
                    }
                  </td>
                  <td class="ledger-page__qty-col" [class.ledger-page__qty--out]="direction(row.transaction.type) === 'Outbound'">
                    {{ direction(row.transaction.type) === 'Outbound' ? '-' : '+' }}{{ row.transaction.quantity }}
                  </td>
                  <td class="ledger-page__qty-col">{{ row.balanceAfter }}</td>
                  <td>{{ row.transaction.createdBy || '—' }}</td>
                  <td>
                    @if (row.transaction.reversalOfTransactionId) {
                      <p-tag severity="info" value="Reversal" />
                    } @else if (reversingTransactionId() === row.transaction.id) {
                      <div class="ledger-page__reverse-inline">
                        <input pInputText placeholder="Reason" [formControl]="reverseReasonControl" />
                        <p-button
                          severity="danger"
                          [loading]="reversing()"
                          [disabled]="reverseReasonControl.invalid"
                          label="Confirm"
                          (onClick)="confirmReversal(row.transaction.id, itemControl.value!, warehouseControl.value!)"
                        />
                        <p-button severity="secondary" [text]="true" label="Cancel" (onClick)="cancelReversal()" />
                      </div>
                    } @else if (permissionService.hasPermission('inventory:ledger:write')) {
                      <p-button severity="secondary" [text]="true" label="Reverse" (onClick)="startReversal(row.transaction.id)" />
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="7">
                    <div class="inventory-empty">
                      <span class="inventory-empty__icon"><i class="pi pi-history" aria-hidden="true"></i></span>
                      <p class="inventory-empty__title">No transactions yet</p>
                      <p class="inventory-empty__subtitle">
                        Use "Post Transaction" above to start building the movement history for this item and warehouse.
                      </p>
                    </div>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </div>

          <p-dialog
            header="Correct Reference"
            [(visible)]="correctReferenceDialogVisible"
            [modal]="true"
            [style]="{ width: '24rem' }"
            [closable]="!correctingReference()"
          >
            <p class="ledger-page__hint">
              Corrects only the reference/reason metadata on this posted transaction -- quantity, type,
              item, and warehouse remain unchanged. Use Reverse instead if the quantity or type was wrong.
            </p>
            <form [formGroup]="correctReferenceForm" (ngSubmit)="saveCorrectedReference()" class="ledger-page__post-form">
              <label class="ledger-page__field">
                Reference Number
                <input pInputText formControlName="referenceNumber" />
              </label>
              <label class="ledger-page__field">
                Reason Code
                <input pInputText formControlName="reasonCode" />
              </label>
              <div class="ledger-page__dialog-actions">
                <p-button
                  type="button"
                  severity="secondary"
                  [text]="true"
                  label="Cancel"
                  [disabled]="correctingReference()"
                  (onClick)="correctReferenceDialogVisible.set(false)"
                />
                <p-button type="submit" [loading]="correctingReference()" label="Save Changes" />
              </div>
            </form>
          </p-dialog>

          <p-dialog
            header="Post Transaction"
            [(visible)]="postDialogVisible"
            [modal]="true"
            [style]="{ width: '32rem' }"
            [closable]="!posting()"
          >
            <p class="ledger-page__hint">
              Records a new movement against this item and warehouse. Corrections should use Reverse on the
              transaction below rather than posting an opposite entry manually.
            </p>
            <form [formGroup]="postForm" (ngSubmit)="postTransaction()" class="ledger-page__post-form">
              <label class="ledger-page__field" for="ledger-post-type">
                Type <span class="ledger-page__required" aria-hidden="true">*</span>
                <p-select inputId="ledger-post-type" formControlName="type" [options]="transactionTypes" />
              </label>

              <label class="ledger-page__field">
                Quantity <span class="ledger-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" formControlName="quantity" />
              </label>
              <label class="ledger-page__field">
                Reference Number
                <input
                  pInputText
                  formControlName="referenceNumber"
                  placeholder="Requisition slip, external PO, patient ID..."
                />
                <p class="ledger-page__hint">
                  Optional external reference only. Document numbers for orders, receipts, and transfers are
                  generated automatically and don't need to be entered here.
                </p>
              </label>
              <label class="ledger-page__field">
                Reason Code
                <input pInputText formControlName="reasonCode" placeholder="Optional..." />
              </label>

              @if (showLotField()) {
                <label class="ledger-page__field">
                  Lot / Batch Number
                  @if (lotRequired()) {
                    <span class="ledger-page__required" aria-hidden="true">*</span>
                  }
                  <input pInputText formControlName="lotNumber" placeholder="Lot number..." />
                </label>
              }
              @if (showExpiryField()) {
                <label class="ledger-page__field" for="ledger-post-expiry-date">
                  Expiry Date
                  @if (expiryRequired()) {
                    <span class="ledger-page__required" aria-hidden="true">*</span>
                  }
                  <p-datepicker inputId="ledger-post-expiry-date" formControlName="expiryDate" dateFormat="yy-mm-dd" />
                </label>
              }

              <div class="ledger-page__dialog-actions">
                <p-button
                  type="button"
                  severity="secondary"
                  [text]="true"
                  label="Cancel"
                  [disabled]="posting()"
                  (onClick)="postDialogVisible.set(false)"
                />
                <p-button type="submit" [loading]="posting()" [disabled]="postForm.invalid" label="Post Transaction" />
              </div>
            </form>
          </p-dialog>
        } @else {
          <div class="ledger-page__empty-card">
            <div class="ledger-page__empty">
              <svg class="ledger-page__empty-illustration" viewBox="0 0 64 64" fill="none" aria-hidden="true">
                <rect x="8" y="22" width="48" height="34" rx="3" stroke="currentColor" stroke-width="2.5" />
                <path d="M8 30h48" stroke="currentColor" stroke-width="2.5" />
                <path d="M22 22v-6a10 10 0 0 1 20 0v6" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" />
                <path d="M24 38h16M24 46h10" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" />
              </svg>
              <p class="inventory-empty__title">Select an Item &amp; Warehouse to View Stock &amp; Ledger</p>
              <p class="inventory-empty__subtitle">
                Choose both above to see on-hand stock and post or reverse transactions.
              </p>
              <a class="ledger-page__empty-cta" routerLink="/stock-overview">
                <i class="pi pi-th-large" aria-hidden="true"></i>
                View Stock Overview instead
              </a>
            </div>
          </div>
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
  private readonly route = inject(ActivatedRoute);
  protected readonly permissionService = inject(PermissionService);

  protected readonly transactionTypes = TRANSACTION_TYPES;

  protected readonly items = signal<Item[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly balance = signal<number | null>(null);
  protected readonly transactions = signal<InventoryTransaction[]>([]);
  protected readonly loadingTransactions = signal(false);
  protected readonly posting = signal(false);
  protected readonly reversing = signal(false);
  protected readonly reversingTransactionId = signal<string | null>(null);
  protected readonly postDialogVisible = signal(false);
  protected readonly correctReferenceDialogVisible = signal(false);
  protected readonly correctingReference = signal(false);
  private correctingTransactionId: string | null = null;

  protected readonly itemControl = this.formBuilder.control<string | null>(null);
  protected readonly warehouseControl = this.formBuilder.control<string | null>(null);
  protected readonly reverseReasonControl = this.formBuilder.nonNullable.control('', Validators.required);

  protected readonly correctReferenceForm = this.formBuilder.nonNullable.group({
    referenceNumber: [''],
    reasonCode: [''],
  });

  protected readonly postForm = this.formBuilder.nonNullable.group({
    type: ['Receipt' as InventoryTransactionType, Validators.required],
    quantity: [0, [Validators.required, Validators.min(0.0001)]],
    referenceNumber: [''],
    reasonCode: [''],
    lotNumber: [''],
    expiryDate: this.formBuilder.control<Date | null>(null),
  });

  protected readonly selectedItem = computed(() => {
    const itemId = this.itemControl.value;
    return this.items().find((item) => item.id === itemId) ?? null;
  });

  private readonly selectedType = toSignal(this.postForm.controls.type.valueChanges, {
    initialValue: this.postForm.controls.type.value,
  });

  protected readonly isInboundType = computed(() => TRANSACTION_DIRECTION[this.selectedType()] === 'Inbound');

  protected readonly showLotField = computed(() => this.isInboundType() && !!this.selectedItem()?.lotTrackingRequired);
  protected readonly showExpiryField = computed(() => this.isInboundType() && !!this.selectedItem()?.expiryTrackingRequired);
  protected readonly lotRequired = computed(() => this.showLotField());
  protected readonly expiryRequired = computed(() => this.showExpiryField());

  // Transactions arrive newest-first; walk backwards from the current balance to derive each
  // row's running balance without a dedicated backend endpoint (list order is unaffected).
  protected readonly transactionRows = computed(() => {
    const currentBalance = this.balance();
    const rows = this.transactions();

    if (currentBalance === null) {
      return rows.map((transaction) => ({ transaction, balanceAfter: transaction.quantity }));
    }

    let runningBalance = currentBalance;
    const result: { transaction: InventoryTransaction; balanceAfter: number }[] = [];

    for (const transaction of rows) {
      result.push({ transaction, balanceAfter: runningBalance });
      const signedQuantity = this.direction(transaction.type) === 'Outbound' ? -transaction.quantity : transaction.quantity;
      runningBalance -= signedQuantity;
    }

    return result;
  });

  protected readonly lastMovementLabel = computed(() => {
    const [latest] = this.transactions();
    return latest ? new Date(latest.createdAt).toLocaleDateString() : '—';
  });

  // The most recent transaction that isn't itself already a reversal and hasn't already been
  // reversed -- the "Reverse Entry" toolbar shortcut targets this one directly, matching the row
  // action already available per-transaction further down the table.
  protected readonly lastReversibleTransactionId = computed(() => {
    const reversedIds = new Set(
      this.transactions()
        .map((t) => t.reversalOfTransactionId)
        .filter((id): id is string => id !== null),
    );
    const candidate = this.transactions().find((t) => !t.reversalOfTransactionId && !reversedIds.has(t.id));
    return candidate?.id ?? null;
  });

  constructor() {
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
    this.warehouseService.list().subscribe((warehouses) => this.warehouses.set(warehouses));

    // Deep-link pre-fill from an "Adjust Stock" quick action elsewhere (e.g. the Items list) --
    // itemId/warehouseId query params select both p-selects so the user lands straight on this
    // item+warehouse's history and post form instead of re-picking them.
    const params = this.route.snapshot.queryParamMap;
    const itemId = params.get('itemId');
    const warehouseId = params.get('warehouseId');

    if (itemId) {
      this.itemControl.setValue(itemId);
    }
    if (warehouseId) {
      this.warehouseControl.setValue(warehouseId);
    }
    if (itemId || warehouseId) {
      this.onSelectionChange();
    }
  }

  protected itemLabel(item: Item | undefined): string {
    return item ? `${item.code} — ${item.name}` : '';
  }

  protected warehouseLabel(warehouse: Warehouse | undefined): string {
    return warehouse ? `${warehouse.code} — ${warehouse.name}` : '';
  }

  protected direction(type: InventoryTransactionType): 'Inbound' | 'Outbound' {
    return TRANSACTION_DIRECTION[type];
  }

  private toDateOnlyString(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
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

    if (this.lotRequired() && !this.postForm.controls.lotNumber.value.trim()) {
      this.toastService.error('This item requires a lot number to be recorded on receipt.');
      return;
    }

    if (this.expiryRequired() && !this.postForm.controls.expiryDate.value) {
      this.toastService.error('This item requires an expiry date to be recorded on receipt.');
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
          lotNumber: value.lotNumber || null,
          expiryDate: value.expiryDate ? this.toDateOnlyString(value.expiryDate) : null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success('Transaction posted.');
          this.postForm.reset({
            type: 'Receipt',
            quantity: 0,
            referenceNumber: '',
            reasonCode: '',
            lotNumber: '',
            expiryDate: null,
          });
          this.posting.set(false);
          this.postDialogVisible.set(false);
          this.refresh(itemId, warehouseId);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? 'Failed to post transaction.');
          this.posting.set(false);
        },
      });
  }

  protected typeLabel(type: InventoryTransactionType): string {
    return TRANSACTION_LABEL[type];
  }

  protected badgeTone(type: InventoryTransactionType): 'success' | 'danger' | 'info' | 'warning' {
    return TRANSACTION_BADGE[type];
  }

  // Client-side only: no backend export endpoint exists, so this builds a CSV from the rows
  // already loaded in the table rather than claiming a server-side export feature that isn't there.
  protected exportLedgerCsv(): void {
    const rows = this.transactionRows();
    if (rows.length === 0) {
      return;
    }

    const header = ['Date & Time', 'Transaction Type', 'Reference #', 'Quantity', 'Balance After', 'Executed By'];
    const csvRows = rows.map((row) => {
      const signedQuantity = this.direction(row.transaction.type) === 'Outbound' ? -row.transaction.quantity : row.transaction.quantity;
      return [
        new Date(row.transaction.createdAt).toISOString(),
        this.typeLabel(row.transaction.type),
        row.transaction.referenceNumber || row.transaction.reasonCode || '',
        signedQuantity,
        row.balanceAfter,
        row.transaction.createdBy || '',
      ];
    });

    const escapeCell = (cell: unknown): string => {
      const value = String(cell);
      return /[",\n]/.test(value) ? `"${value.replace(/"/g, '""')}"` : value;
    };

    const csv = [header, ...csvRows].map((row) => row.map(escapeCell).join(',')).join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    const item = this.selectedItem();
    const warehouseCode = this.warehouses().find((w) => w.id === this.warehouseControl.value)?.code ?? 'warehouse';

    link.href = url;
    link.download = `ledger-${item?.code ?? 'item'}-${warehouseCode}-${new Date().toISOString().slice(0, 10)}.csv`;
    link.click();
    URL.revokeObjectURL(url);
  }

  protected startCorrectReference(transaction: InventoryTransaction): void {
    this.correctingTransactionId = transaction.id;
    this.correctReferenceForm.setValue({
      referenceNumber: transaction.referenceNumber ?? '',
      reasonCode: transaction.reasonCode ?? '',
    });
    this.correctReferenceDialogVisible.set(true);
  }

  protected saveCorrectedReference(): void {
    const transactionId = this.correctingTransactionId;
    const itemId = this.itemControl.value;
    const warehouseId = this.warehouseControl.value;

    if (!transactionId || !itemId || !warehouseId) {
      return;
    }

    const value = this.correctReferenceForm.getRawValue();
    this.correctingReference.set(true);

    this.ledgerService
      .correctTransactionReference(transactionId, value.referenceNumber || null, value.reasonCode || null)
      .subscribe({
        next: () => {
          this.toastService.success('Transaction reference corrected.');
          this.correctingReference.set(false);
          this.correctReferenceDialogVisible.set(false);
          this.correctingTransactionId = null;
          this.refresh(itemId, warehouseId);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? 'Failed to correct transaction reference.');
          this.correctingReference.set(false);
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
