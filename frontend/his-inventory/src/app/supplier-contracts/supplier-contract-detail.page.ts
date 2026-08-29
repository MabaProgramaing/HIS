import { ActivatedRoute, Router } from '@angular/router';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { AppShellLayoutComponent, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { SupplierContractDetail } from './supplier-contract.models';
import { SupplierContractService } from './supplier-contract.service';

@Component({
  selector: 'his-inventory-supplier-contract-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    InventoryNavComponent,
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
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="contract-detail">
        @if (detail(); as data) {
          <header class="contract-detail__header">
            <div>
              <h1>{{ data.header.contractNumber }}</h1>
              <p class="contract-detail__subtitle">
                {{ data.header.supplierName | localizedName: data.header.supplierArabicName }}
              </p>
            </div>

            <div class="contract-detail__actions">
              <p-button
                severity="secondary"
                icon="pi pi-arrow-left"
                [label]="'common.back' | translate"
                (onClick)="back()"
              />

              @if (data.header.status === 'Draft' && permissionService.hasPermission('inventory:contracts:approve')) {
                <p-button [label]="'supplierContracts.activate' | translate" (onClick)="activate(data.header.id)" />
              }
            </div>
          </header>

          @if (data.header.status === 'Active' && !data.header.isActiveToday) {
            <p-message severity="warn" [closable]="false">
              {{ 'supplierContracts.lapsedExplainer' | translate }}
            </p-message>
          }

          @if (data.header.status === 'Terminated') {
            <p-message severity="warn" [closable]="false">
              {{ 'supplierContracts.terminatedExplainer' | translate }}
              @if (data.header.terminationReason) {
                — {{ data.header.terminationReason }}
              }
            </p-message>
          }

          <div class="contract-detail__summary">
            <div class="contract-detail__fact">
              <span class="contract-detail__fact-label">{{ 'common.status' | translate }}</span>
              <span class="contract-detail__fact-value">
                <p-tag
                  [severity]="data.header.isActiveToday ? 'success' : 'secondary'"
                  [value]="'supplierContracts.status.' + data.header.status | translate"
                />
              </span>
            </div>

            <div class="contract-detail__fact">
              <span class="contract-detail__fact-label">{{ 'supplierContracts.effectivePeriod' | translate }}</span>
              <span class="contract-detail__fact-value">
                {{ data.header.effectiveFrom | date: 'mediumDate' }}
                @if (data.header.effectiveTo) {
                  — {{ data.header.effectiveTo | date: 'mediumDate' }}
                } @else {
                  — {{ 'supplierContracts.openEnded' | translate }}
                }
              </span>
            </div>

            <div class="contract-detail__fact">
              <span class="contract-detail__fact-label">{{ 'supplierContracts.currency' | translate }}</span>
              <span class="contract-detail__fact-value">{{ data.header.currencyCode }}</span>
            </div>

            <div class="contract-detail__fact">
              <span class="contract-detail__fact-label">{{ 'supplierContracts.scope' | translate }}</span>
              <span class="contract-detail__fact-value">
                {{ data.header.facilityWarehouseName ?? ('supplierContracts.allFacilities' | translate) }}
              </span>
            </div>

            @if (data.header.paymentTerms) {
              <div class="contract-detail__fact">
                <span class="contract-detail__fact-label">{{ 'supplierContracts.paymentTerms' | translate }}</span>
                <span class="contract-detail__fact-value">{{ data.header.paymentTerms }}</span>
              </div>
            }

            @if (data.header.deliveryTerms) {
              <div class="contract-detail__fact">
                <span class="contract-detail__fact-label">{{ 'supplierContracts.deliveryTerms' | translate }}</span>
                <span class="contract-detail__fact-value">{{ data.header.deliveryTerms }}</span>
              </div>
            }
          </div>

          <p-message severity="info" [closable]="false">
            {{ 'supplierContracts.pricingExplainer' | translate }}
          </p-message>

          <div class="contract-detail__card">
            <p-table [value]="data.lines" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th class="contract-detail__numeric">{{ 'supplierContracts.contractPrice' | translate }}</th>
                  <th>{{ 'supplierContracts.effectivePeriod' | translate }}</th>
                  <th class="contract-detail__numeric">{{ 'supplierContracts.minimumOrderQuantity' | translate }}</th>
                  <th>{{ 'supplierContracts.volumeBreaks' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr [class.contract-detail__superseded]="!row.isInForce">
                  <td>
                    <span class="contract-detail__code">{{ row.itemCode }}</span>
                    <span class="contract-detail__muted">{{ row.itemName | localizedName: row.itemArabicName }}</span>
                  </td>
                  <td class="contract-detail__numeric">{{ row.contractPrice | number: '1.2-4' }}</td>
                  <td>
                    {{ row.effectiveFrom | date: 'mediumDate' }}
                    @if (row.effectiveTo) {
                      — {{ row.effectiveTo | date: 'mediumDate' }}
                    }
                    @if (!row.isInForce) {
                      <span class="contract-detail__muted">{{ 'supplierContracts.superseded' | translate }}</span>
                    }
                  </td>
                  <td class="contract-detail__numeric">
                    {{ row.minimumOrderQuantity ? (row.minimumOrderQuantity | number) : '—' }}
                  </td>
                  <td>
                    @if (row.volumeBreaks.length) {
                      <div class="contract-detail__breaks">
                        @for (vb of row.volumeBreaks; track vb.id) {
                          <p-tag
                            severity="info"
                            [value]="'≥ ' + (vb.minimumQuantity | number) + ' → ' + (vb.price | number: '1.2-4')"
                          />
                        }
                      </div>
                    } @else {
                      <span class="contract-detail__muted">—</span>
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
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './supplier-contract-detail.page.scss',
})
export class SupplierContractDetailPage {
  private readonly contractService = inject(SupplierContractService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly permissionService = inject(PermissionService);
  protected readonly detail = signal<SupplierContractDetail | null>(null);

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    }
  }

  protected back(): void {
    void this.router.navigate(['/supplier-contracts']);
  }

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
