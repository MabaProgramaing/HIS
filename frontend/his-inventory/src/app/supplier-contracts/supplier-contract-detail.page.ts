import { ActivatedRoute } from '@angular/router';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import {LocalizedNamePipe, PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { SkeletonModule } from 'primeng/skeleton';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import { SupplierContractDetail } from './supplier-contract.models';
import { SupplierContractService } from './supplier-contract.service';

@Component({
  selector: 'his-inventory-supplier-contract-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    InventoryPageComponent,
    InventoryDetailPageComponent,
    RecordActionsComponent,
    SkeletonModule,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    MessageModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page bare>
      @if (detail(); as data) {
        <his-inventory-detail-page
          [title]="data.header.contractNumber"
          [subtitle]="data.header.supplierName | localizedName: data.header.supplierArabicName"
          backLink="/supplier-contracts"
          [backLabel]="'nav.supplierContracts' | translate"
        >
          <!-- isActiveToday is the fact that matters: a contract can be status Active and still be
               outside its effective dates, which is exactly the case the lapsed banner explains. -->
          <p-tag
            detail-status
            [severity]="data.header.isActiveToday ? 'success' : 'secondary'"
            [value]="'supplierContracts.status.' + data.header.status | translate"
          />

          <his-inventory-record-actions detail-actions [actions]="actions()" />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'supplierContracts.effectivePeriod' | translate }}</span>
              <span class="inventory-facts__value">
                {{ data.header.effectiveFrom | date: 'mediumDate' }}
                @if (data.header.effectiveTo) {
                  &mdash; {{ data.header.effectiveTo | date: 'mediumDate' }}
                } @else {
                  &mdash; {{ 'supplierContracts.openEnded' | translate }}
                }
              </span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'supplierContracts.currency' | translate }}</span>
              <span class="inventory-facts__value">{{ data.header.currencyCode }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'supplierContracts.scope' | translate }}</span>
              <span class="inventory-facts__value">
                {{ data.header.facilityWarehouseName ?? ('supplierContracts.allFacilities' | translate) }}
              </span>
            </div>
            @if (data.header.paymentTerms) {
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'supplierContracts.paymentTerms' | translate }}</span>
                <span class="inventory-facts__value">{{ data.header.paymentTerms }}</span>
              </div>
            }
            @if (data.header.deliveryTerms) {
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'supplierContracts.deliveryTerms' | translate }}</span>
                <span class="inventory-facts__value">{{ data.header.deliveryTerms }}</span>
              </div>
            }
          </ng-container>

          <ng-container detail-banners>
            @if (data.header.status === 'Active' && !data.header.isActiveToday) {
              <p-message severity="warn" [closable]="false">
                {{ 'supplierContracts.lapsedExplainer' | translate }}
              </p-message>
            }

            @if (data.header.status === 'Terminated') {
              <p-message severity="warn" [closable]="false">
                {{ 'supplierContracts.terminatedExplainer' | translate }}
                @if (data.header.terminationReason) {
                  &mdash; {{ data.header.terminationReason }}
                }
              </p-message>
            }
          </ng-container>

          <section class="inventory-section">
            <p class="inventory-section-hint">{{ 'supplierContracts.pricingExplainer' | translate }}</p>

            <p-table [value]="data.lines" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th class="inventory-numeric">{{ 'supplierContracts.contractPrice' | translate }}</th>
                  <th>{{ 'supplierContracts.effectivePeriod' | translate }}</th>
                  <th class="inventory-numeric">{{ 'supplierContracts.minimumOrderQuantity' | translate }}</th>
                  <th>{{ 'supplierContracts.volumeBreaks' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr [class.contract-detail__superseded]="!row.isInForce">
                  <td>
                    <div class="inventory-identity">
                      <span class="inventory-identity__primary">{{ row.itemCode }}</span>
                      <span class="inventory-identity__secondary">{{ row.itemName | localizedName: row.itemArabicName }}</span>
                    </div>
                  </td>
                  <td class="inventory-numeric">{{ row.contractPrice | number: '1.2-4' }}</td>
                  <td>
                    {{ row.effectiveFrom | date: 'mediumDate' }}
                    @if (row.effectiveTo) {
                      &mdash; {{ row.effectiveTo | date: 'mediumDate' }}
                    }
                    @if (!row.isInForce) {
                      <span class="inventory-identity__secondary">{{ 'supplierContracts.superseded' | translate }}</span>
                    }
                  </td>
                  <td class="inventory-numeric">
                    {{ row.minimumOrderQuantity ? (row.minimumOrderQuantity | number) : '&mdash;' }}
                  </td>
                  <td>
                    @if (row.volumeBreaks.length) {
                      <div class="contract-detail__breaks">
                        @for (vb of row.volumeBreaks; track vb.id) {
                          <!-- Neutral, not info-blue: a volume break is a price tier, not something
                               that needs anyone's attention today. -->
                          <p-tag
                            severity="secondary"
                            [value]="'&ge; ' + (vb.minimumQuantity | number) + ' &rarr; ' + (vb.price | number: '1.2-4')"
                          />
                        }
                      </div>
                    } @else {
                      <span class="inventory-identity__secondary">&mdash;</span>
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="5">
                    <div class="inventory-empty">
                      <span class="inventory-empty__icon"><i class="pi pi-tag" aria-hidden="true"></i></span>
                      <p class="inventory-empty__title">{{ 'supplierContracts.noLinesTitle' | translate }}</p>
                      <p class="inventory-empty__subtitle">{{ 'supplierContracts.noLinesSubtitle' | translate }}</p>
                    </div>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </section>
        </his-inventory-detail-page>
      } @else {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      }
    </his-inventory-page>
  `,
  styleUrl: './supplier-contract-detail.page.scss',
})
export class SupplierContractDetailPage {
  private readonly contractService = inject(SupplierContractService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly route = inject(ActivatedRoute);

  protected readonly permissionService = inject(PermissionService);
  protected readonly detail = signal<SupplierContractDetail | null>(null);

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    }
  }

  /**
   * A contract has one transition worth a button: a Draft becomes Active. The page previously put
   * Back next to it as a filled secondary, so the way out of the screen carried the same weight as
   * the only thing you could do on it.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const data = this.detail();

    if (!data || data.header.status !== 'Draft') {
      return { primary: null, overflow: [] };
    }

    if (!this.permissionService.hasPermission('inventory:contracts:approve')) {
      return { primary: null, overflow: [] };
    }

    return {
      primary: { labelKey: 'supplierContracts.activate', run: () => this.activate(data.header.id) },
      overflow: [],
    };
  });

  protected activate(id: string): void {
    this.contractService.activate(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('supplierContracts.activated'));
        this.load(id);
      },
      error: () => this.toastService.error(this.translate.instant('supplierContracts.activateError')),
    });
  }

  private load(id: string): void {
    this.contractService.get(id).subscribe({
      next: (detail) => this.detail.set(detail),
      error: () => this.toastService.error(this.translate.instant('supplierContracts.loadError')),
    });
  }
}
