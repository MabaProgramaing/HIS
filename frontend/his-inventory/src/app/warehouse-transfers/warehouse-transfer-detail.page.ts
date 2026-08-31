import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {LocalizedNamePipe, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SkeletonModule } from 'primeng/skeleton';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { WarehouseTransfer, WarehouseTransferStatus } from './warehouse-transfer.models';
import { WarehouseTransferService } from './warehouse-transfer.service';

@Component({
  selector: 'his-inventory-warehouse-transfer-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    DatePipe,
    ButtonModule,
    SkeletonModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page bare>
      @if (transfer(); as transfer) {
        <his-inventory-detail-page
          [title]="transfer.number"
          backLink="/warehouse-transfers"
          [backLabel]="'warehouseTransfers.detail.back' | translate"
        >
          <p-tag detail-status [severity]="statusSeverity(transfer.status)" [value]="transfer.status" />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'warehouseTransfers.detail.sourceWarehouse' | translate }}</span>
              <span class="inventory-facts__value">
                {{ transfer.sourceWarehouseName | localizedName: transfer.sourceWarehouseArabicName }}
              </span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'warehouseTransfers.detail.destinationWarehouse' | translate }}</span>
              <span class="inventory-facts__value">
                {{ transfer.destinationWarehouseName | localizedName: transfer.destinationWarehouseArabicName }}
              </span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'warehouseTransfers.detail.reference' | translate }}</span>
              <span class="inventory-facts__value">{{ transfer.referenceNumber || '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'warehouseTransfers.detail.created' | translate }}</span>
              <span class="inventory-facts__value">{{ transfer.createdAt | date: 'medium' }}</span>
            </div>
          </ng-container>

          <p-table [value]="transfer.lines" dataKey="id" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th class="inventory-numeric">{{ 'common.quantity' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>
                  <div class="inventory-identity">
                    <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                    <span class="inventory-identity__secondary">{{ line.itemName | localizedName: line.itemArabicName }}</span>
                  </div>
                </td>
                <td class="inventory-numeric">{{ line.quantity }}</td>
              </tr>
            </ng-template>
          </p-table>
        </his-inventory-detail-page>
      } @else if (loadError()) {
        <div class="inventory-empty">
          <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
          <p class="inventory-empty__title">{{ 'warehouseTransfers.detail.loadFailedTitle' | translate }}</p>
          <p class="inventory-empty__subtitle">{{ loadError() }}</p>
          <p-button severity="secondary" [outlined]="true" [label]="'warehouseTransfers.detail.retry' | translate" (onClick)="retry()" />
        </div>
      } @else {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      }
    </his-inventory-page>
  `,
  styleUrl: './warehouse-transfer-detail.page.scss',
})
export class WarehouseTransferDetailPage {
  private readonly warehouseTransferService = inject(WarehouseTransferService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);

  protected readonly transfer = signal<WarehouseTransfer | null>(null);
  protected readonly loadError = signal<string | null>(null);

  private id: string | null = null;

  constructor() {
    this.id = this.route.snapshot.paramMap.get('id');

    if (this.id) {
      this.load(this.id);
    }
  }

  /**
   * A voided transfer rendered green: the severity was a literal on the tag rather than a function
   * of the status. Transfers only have the two states, so this is the whole map.
   */
  protected statusSeverity(status: WarehouseTransferStatus): 'success' | 'danger' {
    return status === 'Voided' ? 'danger' : 'success';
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
        this.toastService.error(this.translate.instant('warehouseTransfers.detail.loadErrorToast'));
        this.loadError.set(this.translate.instant('warehouseTransfers.detail.loadErrorDetail'));
      },
    });
  }
}
