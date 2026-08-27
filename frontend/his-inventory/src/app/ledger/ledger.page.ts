import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { DatePipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, LanguageService, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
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
import { InventoryTransaction, InventoryTransactionType, StockAvailability } from './ledger.models';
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

const TRANSACTION_LABEL_KEY: Record<InventoryTransactionType, string> = {
  OpeningBalance: 'ledger.transactionTypes.openingBalance',
  Receipt: 'ledger.transactionTypes.inboundReceipt',
  Issue: 'ledger.transactionTypes.outboundIssue',
  PositiveAdjustment: 'ledger.transactionTypes.positiveAdjustment',
  NegativeAdjustment: 'ledger.transactionTypes.negativeAdjustment',
  TransferIn: 'ledger.transactionTypes.transferIn',
  TransferOut: 'ledger.transactionTypes.transferOut',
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
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="ledger-page">
        <header class="ledger-page__header">
          <div>
            <h1>{{ 'ledger.title' | translate }}</h1>
            <p class="ledger-page__subtitle">
              {{ 'ledger.subtitle' | translate }}
            </p>
          </div>
        </header>

        <section class="ledger-page__filter-card" [attr.aria-label]="'ledger.filtersAriaLabel' | translate">
          <div class="ledger-page__filter-grid">
            <label class="ledger-page__field" for="ledger-item-select">
              <span class="ledger-page__field-label"><i class="pi pi-box" aria-hidden="true"></i> {{ 'common.item' | translate }}</span>
              <p-select
                inputId="ledger-item-select"
                [formControl]="itemControl"
                [options]="items()"
                optionLabel="code"
                optionValue="id"
                filter="true"
                filterBy="code,name"
                [placeholder]="'issues.form.searchItemPlaceholder' | translate"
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
              <span class="ledger-page__field-label"><i class="pi pi-building" aria-hidden="true"></i> {{ 'common.warehouse' | translate }}</span>
              <p-select
                inputId="ledger-warehouse-select"
                [formControl]="warehouseControl"
                [options]="warehouses()"
                optionLabel="code"
                optionValue="id"
                filter="true"
                filterBy="code,name"
                [placeholder]="'cycleCounts.form.warehousePlaceholder' | translate"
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
                {{ 'ledger.onHandStock' | translate }}
              </span>
              <span class="inventory-kpi-card__value">{{ balance() ?? '—' }}</span>
              @if (availability(); as a) {
                <span class="ledger-page__availability">
                  {{ 'ledger.available' | translate }}: <strong>{{ a.available }}</strong>
                  · {{ 'ledger.reserved' | translate }}: {{ a.reserved }}
                  · {{ 'ledger.unavailable' | translate }}: {{ a.unavailable }}
                </span>
              }
            </div>
            <div class="inventory-kpi-card">
              <span class="inventory-kpi-card__label">
                <span class="inventory-kpi-card__icon"><i class="pi pi-history" aria-hidden="true"></i></span>
                {{ 'ledger.transactionsShown' | translate }}
              </span>
              <span class="inventory-kpi-card__value">{{ transactions().length }}</span>
            </div>
            <div class="inventory-kpi-card">
              <span class="inventory-kpi-card__label">
                <span class="inventory-kpi-card__icon"><i class="pi pi-clock" aria-hidden="true"></i></span>
                {{ 'ledger.lastMovement' | translate }}
              </span>
              <span class="inventory-kpi-card__value ledger-page__kpi-date">{{ lastMovementLabel() }}</span>
            </div>
          </div>

          <div class="ledger-page__toolbar">
            @if (permissionService.hasPermission('inventory:ledger:write')) {
              <p-button icon="pi pi-plus" [label]="'stockOverview.postReverseTransaction' | translate" (onClick)="postDialogVisible.set(true)" />
              <p-button
                severity="secondary"
                [outlined]="true"
                icon="pi pi-history"
                [label]="'ledger.reverseEntry' | translate"
                [disabled]="!lastReversibleTransactionId()"
                (onClick)="startReversal(lastReversibleTransactionId()!)"
              />
            }
            <p-button
              severity="secondary"
              [outlined]="true"
              icon="pi pi-download"
              [label]="'ledger.exportLedger' | translate"
              [disabled]="transactionRows().length === 0"
              (onClick)="exportLedgerCsv()"
            />
          </div>

          <div class="ledger-page__card">
            <div class="ledger-page__card-header">
              <span class="ledger-page__card-title">{{ 'ledger.transactionHistory' | translate }}</span>
            </div>

            <p-table [value]="transactionRows()" [loading]="loadingTransactions()" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'auditLog.dateAndTime' | translate }}</th>
                  <th>{{ 'ledger.transactionType' | translate }}</th>
                  <th>{{ 'ledger.referenceHash' | translate }}</th>
                  <th class="ledger-page__qty-col">{{ 'common.quantity' | translate }}</th>
                  <th class="ledger-page__qty-col">{{ 'ledger.balanceAfter' | translate }}</th>
                  <th>{{ 'issuesList.executedBy' | translate }}</th>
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
                        [ariaLabel]="'ledger.correctReferenceAriaLabel' | translate"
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
                      <p-tag severity="info" [value]="'ledger.reversal' | translate" />
                    } @else if (reversingTransactionId() === row.transaction.id) {
                      <div class="ledger-page__reverse-inline">
                        <input pInputText [placeholder]="'ledger.reason' | translate" [formControl]="reverseReasonControl" />
                        <p-button
                          severity="danger"
                          [loading]="reversing()"
                          [disabled]="reverseReasonControl.invalid"
                          [label]="'ledger.confirm' | translate"
                          (onClick)="confirmReversal(row.transaction.id, itemControl.value!, warehouseControl.value!)"
                        />
                        <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="cancelReversal()" />
                      </div>
                    } @else if (permissionService.hasPermission('inventory:ledger:write')) {
                      <p-button severity="secondary" [text]="true" [label]="'ledger.reverse' | translate" (onClick)="startReversal(row.transaction.id)" />
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="7">
                    <div class="inventory-empty">
                      <span class="inventory-empty__icon"><i class="pi pi-history" aria-hidden="true"></i></span>
                      <p class="inventory-empty__title">{{ 'ledger.emptyTitle' | translate }}</p>
                      <p class="inventory-empty__subtitle">
                        {{ 'ledger.emptySubtitle' | translate }}
                      </p>
                    </div>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </div>

          <p-dialog
            [header]="'ledger.correctReference' | translate"
            [(visible)]="correctReferenceDialogVisible"
            [modal]="true"
            [style]="{ width: '24rem' }"
            [closable]="!correctingReference()"
          >
            <p class="ledger-page__hint">
              {{ 'ledger.correctReferenceHint' | translate }}
            </p>
            <form [formGroup]="correctReferenceForm" (ngSubmit)="saveCorrectedReference()" class="ledger-page__post-form">
              <label class="ledger-page__field">
                {{ 'warehouseTransfers.form.referenceNumber' | translate }}
                <input pInputText formControlName="referenceNumber" />
              </label>
              <label class="ledger-page__field">
                {{ 'ledger.reasonCode' | translate }}
                <input pInputText formControlName="reasonCode" />
              </label>
              <div class="ledger-page__dialog-actions">
                <p-button
                  type="button"
                  severity="secondary"
                  [text]="true"
                  [label]="'common.cancel' | translate"
                  [disabled]="correctingReference()"
                  (onClick)="correctReferenceDialogVisible.set(false)"
                />
                <p-button type="submit" [loading]="correctingReference()" [label]="'suppliers.list.saveChanges' | translate" />
              </div>
            </form>
          </p-dialog>

          <p-dialog
            [header]="'stockOverview.postReverseTransaction' | translate"
            [(visible)]="postDialogVisible"
            [modal]="true"
            [style]="{ width: '32rem' }"
            [closable]="!posting()"
          >
            <p class="ledger-page__hint">
              {{ 'ledger.postTransactionHint' | translate }}
            </p>
            <form [formGroup]="postForm" (ngSubmit)="postTransaction()" class="ledger-page__post-form">
              <label class="ledger-page__field" for="ledger-post-type">
                {{ 'ledger.type' | translate }} <span class="ledger-page__required" aria-hidden="true">*</span>
                <p-select inputId="ledger-post-type" formControlName="type" [options]="transactionTypes" />
              </label>

              <label class="ledger-page__field">
                {{ 'common.quantity' | translate }} <span class="ledger-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" formControlName="quantity" />
              </label>
              <label class="ledger-page__field">
                {{ 'warehouseTransfers.form.referenceNumber' | translate }}
                <input
                  pInputText
                  formControlName="referenceNumber"
                  [placeholder]="'ledger.referenceNumberPlaceholder' | translate"
                />
                <p class="ledger-page__hint">
                  {{ 'ledger.referenceNumberHint' | translate }}
                </p>
              </label>
              <label class="ledger-page__field">
                {{ 'ledger.reasonCode' | translate }}
                <input pInputText formControlName="reasonCode" [placeholder]="'ledger.optionalPlaceholder' | translate" />
              </label>

              @if (showLotField()) {
                <label class="ledger-page__field">
                  {{ 'purchaseOrders.detail.lotBatchNumber' | translate }}
                  @if (lotRequired()) {
                    <span class="ledger-page__required" aria-hidden="true">*</span>
                  }
                  <input pInputText formControlName="lotNumber" [placeholder]="'issues.form.lotNumberPlaceholder' | translate" />
                </label>
              }
              @if (showExpiryField()) {
                <label class="ledger-page__field" for="ledger-post-expiry-date">
                  {{ 'issues.form.expiryDate' | translate }}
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
                  [label]="'common.cancel' | translate"
                  [disabled]="posting()"
                  (onClick)="postDialogVisible.set(false)"
                />
                <p-button type="submit" [loading]="posting()" [disabled]="postForm.invalid" [label]="'stockOverview.postReverseTransaction' | translate" />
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
              <p class="inventory-empty__title">{{ 'ledger.selectPromptTitle' | translate }}</p>
              <p class="inventory-empty__subtitle">
                {{ 'ledger.selectPromptSubtitle' | translate }}
              </p>
              <a class="ledger-page__empty-cta" routerLink="/stock-overview">
                <i class="pi pi-th-large" aria-hidden="true"></i>
                {{ 'ledger.viewStockOverviewInstead' | translate }}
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
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);

  private localizedName(entity: { name: string; arabicName?: string | null }): string {
    return this.languageService.language() === 'ar' && entity.arabicName ? entity.arabicName : entity.name;
  }
  protected readonly permissionService = inject(PermissionService);

  protected readonly transactionTypes = TRANSACTION_TYPES;

  protected readonly items = signal<Item[]>([]);
  protected readonly warehouses = signal<Warehouse[]>([]);
  protected readonly balance = signal<number | null>(null);
  protected readonly availability = signal<StockAvailability | null>(null);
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
    return item ? `${item.code} — ${this.localizedName(item)}` : '';
  }

  protected warehouseLabel(warehouse: Warehouse | undefined): string {
    return warehouse ? `${warehouse.code} — ${this.localizedName(warehouse)}` : '';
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
      this.toastService.error(this.translate.instant('purchaseOrders.detail.lotRequiredError'));
      return;
    }

    if (this.expiryRequired() && !this.postForm.controls.expiryDate.value) {
      this.toastService.error(this.translate.instant('purchaseOrders.detail.expiryRequiredError'));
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
          this.toastService.success(this.translate.instant('ledger.postedToast'));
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
          this.toastService.error(error.error?.detail ?? this.translate.instant('ledger.postError'));
          this.posting.set(false);
        },
      });
  }

  protected typeLabel(type: InventoryTransactionType): string {
    return this.translate.instant(TRANSACTION_LABEL_KEY[type]);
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

    const header = [
      this.translate.instant('auditLog.dateAndTime'),
      this.translate.instant('ledger.transactionType'),
      this.translate.instant('ledger.referenceHash'),
      this.translate.instant('common.quantity'),
      this.translate.instant('ledger.balanceAfter'),
      this.translate.instant('issuesList.executedBy'),
    ];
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
          this.toastService.success(this.translate.instant('ledger.referenceCorrectedToast'));
          this.correctingReference.set(false);
          this.correctReferenceDialogVisible.set(false);
          this.correctingTransactionId = null;
          this.refresh(itemId, warehouseId);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('ledger.correctReferenceError'));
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
        this.toastService.success(this.translate.instant('ledger.reversedToast'));
        this.reversing.set(false);
        this.reversingTransactionId.set(null);
        this.refresh(itemId, warehouseId);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('ledger.reverseError'));
        this.reversing.set(false);
      },
    });
  }

  private refresh(itemId: string, warehouseId: string): void {
    this.ledgerService.getBalance(itemId, warehouseId).subscribe((balance) => this.balance.set(balance.quantityOnHand));
    this.ledgerService.getAvailability(itemId, warehouseId).subscribe((a) => this.availability.set(a));

    this.loadingTransactions.set(true);

    this.ledgerService.listTransactions(itemId, warehouseId, null).subscribe({
      next: (page) => {
        this.transactions.set([...page.items]);
        this.loadingTransactions.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('ledger.loadTransactionsError'));
        this.loadingTransactions.set(false);
      },
    });
  }
}
