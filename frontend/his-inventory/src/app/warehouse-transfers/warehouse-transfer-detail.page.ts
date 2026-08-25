import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { WarehouseTransfer } from './warehouse-transfer.models';
import { WarehouseTransferService } from './warehouse-transfer.service';

@Component({
  selector: 'his-inventory-warehouse-transfer-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, RouterLink, InventoryNavComponent, DatePipe, ButtonModule, TableModule, TagModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      @if (transfer(); as transfer) {
        <div class="warehouse-transfer-detail">
          <p-button
            severity="secondary"
            [text]="true"
            icon="pi pi-arrow-left"
            label="Back to Warehouse Transfers"
            routerLink="/warehouse-transfers"
          />

          <header class="warehouse-transfer-detail__header">
            <div class="warehouse-transfer-detail__title-row">
              <h1>{{ transfer.number }}</h1>
              <p-tag class="warehouse-transfer-detail__status" severity="success" [value]="transfer.status" />
            </div>

            <dl class="warehouse-transfer-detail__meta">
              <dt>Source Warehouse</dt>
              <dd>{{ transfer.sourceWarehouseName }}</dd>
              <dt>Destination Warehouse</dt>
              <dd>{{ transfer.destinationWarehouseName }}</dd>
              <dt>Reference</dt>
              <dd>{{ transfer.referenceNumber || '—' }}</dd>
              <dt>Created</dt>
              <dd>{{ transfer.createdAt | date: 'medium' }}</dd>
            </dl>
          </header>

          <div class="warehouse-transfer-detail__section-title">Transfer Lines</div>

          <div class="warehouse-transfer-detail__card">
            <p-table [value]="transfer.lines" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>Item</th>
                  <th>Quantity</th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.itemCode }} — {{ line.itemName }}</td>
                  <td>{{ line.quantity }}</td>
                </tr>
              </ng-template>
            </p-table>
          </div>
        </div>
      } @else if (loadError()) {
        <div class="inventory-empty">
          <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
          <p class="inventory-empty__title">Failed to load this warehouse transfer</p>
          <p class="inventory-empty__subtitle">{{ loadError() }}</p>
          <p-button severity="secondary" [outlined]="true" label="Retry" (onClick)="retry()" />
        </div>
      } @else {
        <p>Loading...</p>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: './warehouse-transfer-detail.page.scss',
})
export class WarehouseTransferDetailPage {
  private readonly warehouseTransferService = inject(WarehouseTransferService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly transfer = signal<WarehouseTransfer | null>(null);
  protected readonly loadError = signal<string | null>(null);

  private id: string | null = null;

  constructor() {
    this.id = this.route.snapshot.paramMap.get('id');

    if (this.id) {
      this.load(this.id);
    }
  }

  protected retry(): void {
    if (this.id) {
      this.loadError.set(null);
      this.load(this.id);
    }
  }

  private load(id: string): void {
    this.warehouseTransferService.getById(id).subscribe({
      next: (transfer) => this.transfer.set(transfer),
      error: () => {
        this.toastService.error('Failed to load warehouse transfer.');
        this.loadError.set('The transfer could not be loaded. It may not exist, or there was a network problem.');
      },
    });
  }
}
