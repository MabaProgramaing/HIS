import { ChangeDetectionStrategy, Component, computed, inject, input, model, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { InventoryDrawerComponent } from './inventory-drawer.component';
import { InventoryTransactionType } from '../ledger/ledger.models';
import { LedgerService } from '../ledger/ledger.service';

interface AdjustStockTarget {
  readonly id: string;
  readonly code: string;
  readonly name: string;
}

/**
 * Adjusting stock without leaving the list you found the item in.
 *
 * Before this, "Adjust stock" on an item row navigated to /ledger with the item pre-selected, so
 * correcting three counts meant three round trips and losing your scroll position, filters and
 * place in the list each time. Stock corrections come in runs -- someone walks a shelf and fixes
 * what they find -- so that round trip was the single most expensive interaction in the module.
 *
 * The drawer posts through the same LedgerService.postTransaction the ledger page uses, so this is
 * a second entry point to one behaviour rather than a parallel implementation of it.
 */
@Component({
  selector: 'his-inventory-adjust-stock-drawer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, ButtonModule, InputTextModule, SelectModule, InventoryDrawerComponent, TranslatePipe],
  template: `
    <his-inventory-drawer
      [(visible)]="visible"
      [header]="'adjustStockDrawer.title' | translate"
      [busy]="submitting()"
    >
      @if (item(); as target) {
        <p class="adjust-stock__target">
          <strong>{{ target.code }}</strong>
          <span>{{ target.name }}</span>
        </p>

        <div class="inventory-field">
          <label for="adjust-warehouse">{{ 'adjustStockDrawer.warehouse' | translate }}</label>
          <p-select
            inputId="adjust-warehouse"
            [options]="warehouses()"
            optionLabel="label"
            optionValue="value"
            [(ngModel)]="warehouseId"
          />
        </div>

        <div class="inventory-field">
          <label for="adjust-direction">{{ 'adjustStockDrawer.direction' | translate }}</label>
          <p-select inputId="adjust-direction" [options]="directions()" optionLabel="label" optionValue="value" [(ngModel)]="direction" />
        </div>

        <div class="inventory-field">
          <label for="adjust-quantity">{{ 'adjustStockDrawer.quantity' | translate }}</label>
          <input id="adjust-quantity" pInputText type="number" min="1" [(ngModel)]="quantity" />
        </div>

        <div class="inventory-field">
          <label for="adjust-reason">{{ 'adjustStockDrawer.reason' | translate }}</label>
          <input id="adjust-reason" pInputText [(ngModel)]="reason" />
          <p class="adjust-stock__hint">{{ 'adjustStockDrawer.reasonRequired' | translate }}</p>
        </div>
      }

      <ng-container footer>
        <p-button
          type="button"
          severity="secondary"
          [text]="true"
          [label]="'common.cancel' | translate"
          [disabled]="submitting()"
          (onClick)="visible.set(false)"
        />
        <p-button
          type="button"
          [label]="'adjustStockDrawer.post' | translate"
          [loading]="submitting()"
          [disabled]="!canSubmit()"
          (onClick)="submit()"
        />
      </ng-container>
    </his-inventory-drawer>
  `,
  styleUrl: './adjust-stock-drawer.component.scss',
})
export class AdjustStockDrawerComponent {
  private readonly ledgerService = inject(LedgerService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  readonly visible = model(false);

  /** The row being adjusted. Null closes the drawer's content without unmounting it. */
  readonly item = input<AdjustStockTarget | null>(null);

  readonly warehouses = input<{ label: string; value: string }[]>([]);

  /** Lets the opening list refresh itself once a posting lands. */
  readonly posted = output<void>();

  protected readonly submitting = signal(false);
  protected warehouseId: string | null = null;
  protected direction: 'increase' | 'decrease' = 'increase';
  protected quantity: number | null = null;
  protected reason = '';

  protected readonly directions = computed(() => [
    { label: this.translate.instant('adjustStockDrawer.increase'), value: 'increase' },
    { label: this.translate.instant('adjustStockDrawer.decrease'), value: 'decrease' },
  ]);

  /**
   * A reason is required, not optional. A quantity change with no explanation is exactly what an
   * auditor cannot reconstruct later, and this is the screen where that explanation is cheapest to
   * capture.
   */
  protected canSubmit(): boolean {
    return (
      !this.submitting() &&
      !!this.warehouseId &&
      !!this.quantity &&
      this.quantity > 0 &&
      this.reason.trim().length > 0
    );
  }

  protected submit(): void {
    const target = this.item();
    if (!target || !this.canSubmit() || !this.warehouseId || !this.quantity) {
      return;
    }

    this.submitting.set(true);

    const type: InventoryTransactionType =
      this.direction === 'increase' ? 'PositiveAdjustment' : 'NegativeAdjustment';

    this.ledgerService
      .postTransaction(
        {
          type,
          itemId: target.id,
          warehouseId: this.warehouseId,
          quantity: this.quantity,
          locationId: null,
          referenceNumber: null,
          reasonCode: this.reason.trim(),
          lotNumber: null,
          expiryDate: null,
        },
        // A fresh key per attempt: the drawer blocks dismissal while this is in flight, so a retry
        // is a deliberate second submission rather than an accidental duplicate of the first.
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('adjustStockDrawer.posted'));
          this.submitting.set(false);
          this.reset();
          this.visible.set(false);
          this.posted.emit();
        },
        error: () => {
          this.toastService.error(this.translate.instant('adjustStockDrawer.postError'));
          this.submitting.set(false);
        },
      });
  }

  private reset(): void {
    this.quantity = null;
    this.reason = '';
    this.direction = 'increase';
  }
}
