import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { TableModule } from 'primeng/table';
import { MessageModule } from 'primeng/message';
import { SkeletonModule } from 'primeng/skeleton';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { Observable } from 'rxjs';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import { QuotationComparison, QuotationComparisonCell, Rfq, SupplierQuotation } from './rfq.models';
import { RfqService } from './rfq.service';

/**
 * P52: RFQ detail — lines, invited suppliers and their responses, the captured quotations, and the
 * side-by-side award comparison grid (spec §6.4). Awarding a line is done from the comparison cell.
 */
@Component({
  selector: 'his-inventory-rfq-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    RecordActionsComponent,
    MessageModule,
    SkeletonModule,
    TabsModule,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CardModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page bare>
      @if (rfq(); as r) {
        <his-inventory-detail-page
          [title]="r.number"
          backLink="/rfqs"
          [backLabel]="'rfqs.backToList' | translate"
        >
          <ng-container detail-status>
            <p-tag severity="secondary" [value]="'rfqStatus.' + r.status | translate" />
            <p-tag severity="secondary" [value]="'v' + r.version" />
          </ng-container>

          <his-inventory-record-actions detail-actions [actions]="actions()" />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'rfqs.responseDue' | translate }}</span>
              <span class="inventory-facts__value">
                {{ r.responseDueDate ? (r.responseDueDate | date: 'yyyy-MM-dd') : '&mdash;' }}
              </span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.createdAt' | translate }}</span>
              <span class="inventory-facts__value">{{ r.createdAt | date: 'medium' }}</span>
            </div>
            @if (r.sentAt) {
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'rfqs.sentAt' | translate }}</span>
                <span class="inventory-facts__value">{{ r.sentAt | date: 'medium' }}</span>
              </div>
            }
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'rfqs.invitedSuppliers' | translate }}</span>
              <span class="inventory-facts__value">{{ r.invitations.length }}</span>
            </div>
          </ng-container>

          <ng-container detail-banners>
            @if (r.notes) {
              <p-message severity="info" [closable]="false">{{ r.notes }}</p-message>
            }
          </ng-container>

          <!-- Comparison leads when there is one: everything else on this page is preparation, and
               the comparison is where the buying decision is actually made. It used to be the third
               of four stacked cards. -->
          <p-tabs [value]="hasComparison() ? 'comparison' : 'lines'">
            <p-tablist>
              @if (hasComparison()) {
                <p-tab value="comparison">{{ 'rfqs.comparison' | translate }}</p-tab>
              }
              <p-tab value="lines">
                {{ 'rfqs.lines' | translate }}
                <span class="inventory-tab-count">{{ r.lines.length }}</span>
              </p-tab>
              <p-tab value="suppliers">
                {{ 'rfqs.invitedSuppliers' | translate }}
                <span class="inventory-tab-count">{{ r.invitations.length }}</span>
              </p-tab>
              @if (quotations().length) {
                <p-tab value="quotations">
                  {{ 'rfqs.quotations' | translate }}
                  <span class="inventory-tab-count">{{ quotations().length }}</span>
                </p-tab>
              }
            </p-tablist>

            <p-tabpanels>
              @if (comparison(); as c) {
                @if (c.rows.length > 0) {
                  <p-tabpanel value="comparison">
                    <p class="inventory-section-hint">{{ 'rfqs.comparisonHint' | translate }}</p>

                    <div class="rfq-detail__comparison">
                      @for (row of c.rows; track row.rfqLineId) {
                        <div class="rfq-detail__comparison-row">
                          <h3 class="inventory-section-title">
                            {{ row.itemCode }} &mdash; {{ row.itemName }} ({{ row.quantity }})
                          </h3>
                          <p-table [value]="row.offers" styleClass="inventory-table">
                            <ng-template #header>
                              <tr>
                                <th>{{ 'rfqs.supplier' | translate }}</th>
                                <th class="inventory-numeric">{{ 'rfqs.unitPrice' | translate }}</th>
                                <th class="inventory-numeric">{{ 'rfqs.lineTotal' | translate }}</th>
                                <th class="inventory-numeric">{{ 'rfqs.leadTime' | translate }}</th>
                                <th>{{ 'rfqs.history' | translate }}</th>
                                <th>{{ 'rfqs.awardState' | translate }}</th>
                                <th></th>
                              </tr>
                            </ng-template>
                            <ng-template #body let-offer>
                              <tr [class.rfq-detail__offer--best]="isBestPrice(row.offers, offer)">
                                <td>
                                  {{ offer.supplierName }}
                                  @if (offer.isExpired) {
                                    <p-tag severity="danger" [value]="'rfqs.expired' | translate" />
                                  }
                                  @if (offer.isStaleVersion) {
                                    <p-tag severity="warn" [value]="'rfqs.staleVersion' | translate" />
                                  }
                                </td>
                                <td class="inventory-numeric">{{ offer.unitPrice | number: '1.2-4' }} {{ offer.currency }}</td>
                                <td class="inventory-numeric">{{ offer.lineTotal | number: '1.2-2' }}</td>
                                <td class="inventory-numeric">{{ offer.leadTimeDays !== null ? offer.leadTimeDays : '&mdash;' }}</td>
                                <td>
                                  @if (offer.onTimeDeliveryRate !== null) {
                                    {{ offer.onTimeDeliveryRate }}%
                                  } @else {
                                    <span class="inventory-identity__secondary">
                                      {{ 'rfqs.receiptsCount' | translate: { count: offer.priorReceiptCount } }}
                                    </span>
                                  }
                                </td>
                                <td><p-tag severity="secondary" [value]="'quotationAwardState.' + offer.awardState | translate" /></td>
                                <td>
                                  @if (
                                    offer.awardState === 'Pending' &&
                                    offer.isAvailable &&
                                    permissionService.hasPermission('inventory:quotations:award')
                                  ) {
                                    <p-button
                                      size="small"
                                      [label]="'rfqs.award' | translate"
                                      (onClick)="award(offer)"
                                      [loading]="acting()"
                                    />
                                  }
                                </td>
                              </tr>
                            </ng-template>
                          </p-table>
                        </div>
                      }
                    </div>
                  </p-tabpanel>
                }
              }

              <p-tabpanel value="lines">
                <p-table [value]="r.lines" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th class="inventory-numeric">{{ 'rfqs.quantity' | translate }}</th>
                      <th>{{ 'rfqs.specNotes' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-line>
                    <tr>
                      <td>
                        <div class="inventory-identity">
                          <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                          <span class="inventory-identity__secondary">{{ line.itemName }}</span>
                        </div>
                      </td>
                      <td class="inventory-numeric">{{ line.quantity }}</td>
                      <td>{{ line.specNotes || '&mdash;' }}</td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-tabpanel>

              <p-tabpanel value="suppliers">
                <p-table [value]="r.invitations" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.name' | translate }}</th>
                      <th>{{ 'rfqs.response' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-invitation>
                    <tr>
                      <td>
                        <div class="inventory-identity">
                          <span class="inventory-identity__primary">{{ invitation.supplierCode }}</span>
                          <span class="inventory-identity__secondary">{{ invitation.supplierName }}</span>
                        </div>
                      </td>
                      <td><p-tag severity="secondary" [value]="'rfqInvitationResponse.' + invitation.response | translate" /></td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-tabpanel>

              @if (quotations().length > 0) {
                <p-tabpanel value="quotations">
                  <p-table [value]="quotations()" styleClass="inventory-table">
                    <ng-template #header>
                      <tr>
                        <th>{{ 'rfqs.number' | translate }}</th>
                        <th>{{ 'rfqs.supplier' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th>{{ 'rfqs.validUntil' | translate }}</th>
                        <th class="inventory-numeric">{{ 'rfqs.netTotal' | translate }}</th>
                      </tr>
                    </ng-template>
                    <ng-template #body let-q>
                      <tr>
                        <td>{{ q.number }}</td>
                        <td>{{ q.supplierName }}</td>
                        <td><p-tag severity="secondary" [value]="'quotationStatus.' + q.status | translate" /></td>
                        <td>{{ q.validUntil ? (q.validUntil | date: 'yyyy-MM-dd') : '&mdash;' }}</td>
                        <td class="inventory-numeric">{{ q.netTotal | number: '1.2-2' }} {{ q.currency }}</td>
                      </tr>
                    </ng-template>
                  </p-table>
                </p-tabpanel>
              }
            </p-tabpanels>
          </p-tabs>
        </his-inventory-detail-page>
      } @else if (loadError(); as error) {
        <div class="inventory-empty">
          <p class="inventory-empty__title">{{ error }}</p>
          <a routerLink="/rfqs">{{ 'rfqs.backToList' | translate }}</a>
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
  styleUrl: './rfqs.page.scss',
})
export class RfqDetailPage {
  protected readonly rfqService = inject(RfqService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly rfq = signal<Rfq | null>(null);
  protected readonly quotations = signal<SupplierQuotation[]>([]);
  protected readonly comparison = signal<QuotationComparison | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly acting = signal(false);

  private id = '';

  constructor() {
    this.id = this.route.snapshot.paramMap.get('id') ?? '';
    if (this.id) {
      this.load();
    }
  }

  /** Highlights the cheapest available offer on a row so the buyer sees it at a glance. */
  protected isBestPrice(offers: QuotationComparisonCell[], offer: QuotationComparisonCell): boolean {
    if (!offer.isAvailable || offer.unitPrice === null) {
      return false;
    }
    const prices = offers.filter((o) => o.isAvailable && o.unitPrice !== null).map((o) => o.unitPrice as number);
    return prices.length > 0 && offer.unitPrice === Math.min(...prices);
  }

  protected award(offer: QuotationComparisonCell): void {
    if (!offer.quotationLineId) {
      return;
    }
    this.act(
      this.rfqService.awardLines(
        offer.quotationId,
        [{ quotationLineId: offer.quotationLineId, rationale: null }],
        this.translate.instant('rfqs.notAwardedDefaultReason'),
      ),
    );
  }

  /** Whether there is anything to compare, so the tab can lead when there is and vanish when not. */
  protected readonly hasComparison = computed(() => (this.comparison()?.rows.length ?? 0) > 0);

  /**
   * An RFQ has one forward move at a time: a Draft is sent, a Sent one is closed. Cancelling a
   * draft is discarding it, so it belongs in the overflow rather than beside Send.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const r = this.rfq();

    if (!r || !this.permissionService.hasPermission('inventory:rfqs:write')) {
      return { primary: null, overflow: [] };
    }

    const busy = this.acting();

    switch (r.status) {
      case 'Draft':
        return {
          primary: { labelKey: 'rfqs.send', busy, run: () => this.act(this.rfqService.send(r.id)) },
          overflow: [
            {
              label: this.translate.instant('rfqs.cancel'),
              icon: 'pi pi-times',
              styleClass: 'inventory-menu-item--danger',
              command: () => this.act(this.rfqService.cancel(r.id)),
            },
          ],
        };

      case 'Sent':
        return {
          primary: null,
          secondary: { labelKey: 'rfqs.close', busy, run: () => this.act(this.rfqService.close(r.id)) },
          overflow: [],
        };

      default:
        return { primary: null, overflow: [] };
    }
  });

  protected act(call: Observable<void>): void {
    this.acting.set(true);
    call.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('rfqs.actionSuccess'));
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('rfqs.actionError'));
        this.acting.set(false);
      },
    });
  }

  private load(): void {
    this.rfqService.getById(this.id).subscribe({
      next: (r) => {
        this.rfq.set(r);
        this.loadError.set(null);
      },
      error: () => {
        this.toastService.error(this.translate.instant('rfqs.loadError'));
        this.loadError.set(this.translate.instant('rfqs.loadError'));
      },
    });

    this.rfqService.listQuotations(this.id).subscribe({
      next: (list) => this.quotations.set(list),
      error: () => this.quotations.set([]),
    });

    this.rfqService.getComparison(this.id).subscribe({
      next: (c) => this.comparison.set(c),
      error: () => this.comparison.set(null),
    });
  }
}
