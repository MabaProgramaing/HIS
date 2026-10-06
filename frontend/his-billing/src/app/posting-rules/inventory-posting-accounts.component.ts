import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiClient, SelectComponent, ToastService } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
  { purpose: 'InventoryAsset', label: 'postingRules.inventory.purposes.InventoryAsset.label', hint: 'postingRules.inventory.purposes.InventoryAsset.hint' },
  { purpose: 'GoodsReceivedNotInvoiced', label: 'postingRules.inventory.purposes.GoodsReceivedNotInvoiced.label', hint: 'postingRules.inventory.purposes.GoodsReceivedNotInvoiced.hint' },
  { purpose: 'CostOfGoodsSold', label: 'postingRules.inventory.purposes.CostOfGoodsSold.label', hint: 'postingRules.inventory.purposes.CostOfGoodsSold.hint' },
  { purpose: 'ConsumptionExpense', label: 'postingRules.inventory.purposes.ConsumptionExpense.label', hint: 'postingRules.inventory.purposes.ConsumptionExpense.hint' },
  { purpose: 'WriteOffExpense', label: 'postingRules.inventory.purposes.WriteOffExpense.label', hint: 'postingRules.inventory.purposes.WriteOffExpense.hint' },
  { purpose: 'AdjustmentVariance', label: 'postingRules.inventory.purposes.AdjustmentVariance.label', hint: 'postingRules.inventory.purposes.AdjustmentVariance.hint' },
];

/**
 * The central inventory posting map (spec §27): which ledger account each kind of stock movement books to. Facility
 * overrides are kept by the API but not edited here.
 */
@Component({
  selector: 'his-billing-inventory-posting-accounts',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, SelectComponent, CardModule, TranslatePipe],
  template: `
    <p-card [header]="'postingRules.inventory.title' | translate">
      <p class="pr-page__subtitle">{{ 'postingRules.inventory.subtitle' | translate }}</p>
      <div class="pr-page__row">
        @for (row of rows(); track row.purpose) {
          <div>
            <gl-select
              [label]="row.label | translate"
              [options]="accountOptions()"
              optionLabel="label"
              optionValue="id"
              [filter]="true"
              filterBy="label"
              [showClear]="true"
              [placeholder]="'postingRules.inventory.notMapped' | translate"
              [ngModel]="row.accountId"
              (ngModelChange)="set(row.purpose, $event)"
            />
            <small class="pr-page__subtitle">{{ row.hint | translate }}</small>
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
  private readonly translate = inject(TranslateService);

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
        this.toastService.success(this.translate.instant('postingRules.inventory.toast.saved'));
        this.load();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('postingRules.inventory.toast.saveFailed')),
    });
  }

  private load(): void {
    this.apiClient.get<InventoryPostingAccountMap[]>('/billing/inventory-posting-accounts').subscribe((maps) => this.maps.set(maps));
  }
}
