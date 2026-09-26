import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiClient, SelectComponent, ToastService } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { Account } from '../accounts/account.models';

type InventoryPostingPurpose =
  | 'InventoryAsset'
  | 'GoodsReceivedNotInvoiced'
  | 'ConsumptionExpense'
  | 'WriteOffExpense'
  | 'AdjustmentVariance'
  | 'CostOfGoodsSold';

interface InventoryPostingAccountMap {
  id: string;
  purpose: InventoryPostingPurpose;
  facilityId: string | null;
  accountId: string;
  accountCode: string;
  accountName: string;
  isActive: boolean;
}

const PURPOSES: { purpose: InventoryPostingPurpose; label: string; hint: string }[] = [
  { purpose: 'InventoryAsset', label: 'Inventory', hint: 'Stock on hand -- every movement debits or credits it.' },
  { purpose: 'GoodsReceivedNotInvoiced', label: 'Goods Received Not Invoiced', hint: 'Accrued at receipt, cleared by the purchase invoice.' },
  { purpose: 'CostOfGoodsSold', label: 'Cost of Goods Sold', hint: 'Goods delivered to customers. Leave empty to keep costing them to Consumption Expense.' },
  { purpose: 'ConsumptionExpense', label: 'Consumption Expense', hint: 'Stock issued for internal use.' },
  { purpose: 'WriteOffExpense', label: 'Write-off Expense', hint: 'Disposal, expiry and destruction.' },
  { purpose: 'AdjustmentVariance', label: 'Adjustment Variance', hint: 'Count gains and losses.' },
];

/**
 * The central inventory posting map (spec §27): which ledger account each kind of stock movement books to. Facility
 * overrides are kept by the API but not edited here.
 */
@Component({
  selector: 'his-billing-inventory-posting-accounts',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, SelectComponent, CardModule],
  template: `
    <p-card header="Inventory Posting Accounts">
      <p class="pr-page__subtitle">Where stock movements post in the ledger. A delivery to a customer posts Dr Cost of Goods Sold / Cr Inventory once Cost of Goods Sold is mapped.</p>
      <div class="pr-page__row">
        @for (row of rows(); track row.purpose) {
          <div>
            <gl-select
              [label]="row.label"
              [options]="accountOptions()"
              optionLabel="label"
              optionValue="id"
              [filter]="true"
              filterBy="label"
              [showClear]="true"
              placeholder="(not mapped)"
              [ngModel]="row.accountId"
              (ngModelChange)="set(row.purpose, $event)"
            />
            <small class="pr-page__subtitle">{{ row.hint }}</small>
          </div>
        }
      </div>
    </p-card>
  `,
  styleUrl: './posting-rule-list.page.scss',
})
export class InventoryPostingAccountsComponent {
  private readonly apiClient = inject(ApiClient);
  private readonly toastService = inject(ToastService);

  readonly accounts = input<Account[]>([]);

  private readonly maps = signal<InventoryPostingAccountMap[]>([]);

  protected readonly accountOptions = computed(() =>
    this.accounts()
      .filter((a) => a.isPostingAccount)
      .map((a) => ({ id: a.id, label: `${a.code} -- ${a.name}` })),
  );

  protected readonly rows = computed(() =>
    PURPOSES.map((p) => ({
      ...p,
      accountId: this.maps().find((m) => m.purpose === p.purpose && m.facilityId === null && m.isActive)?.accountId ?? null,
    })),
  );

  constructor() {
    this.load();
  }

  protected set(purpose: InventoryPostingPurpose, accountId: string | null): void {
    this.apiClient.put<void>('/billing/inventory-posting-accounts', { purpose, facilityId: null, accountId: accountId ?? null }).subscribe({
      next: () => {
        this.toastService.success('Inventory posting account saved.');
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to save the inventory posting account.'),
    });
  }

  private load(): void {
    this.apiClient.get<InventoryPostingAccountMap[]>('/billing/inventory-posting-accounts').subscribe((maps) => this.maps.set(maps));
  }
}
