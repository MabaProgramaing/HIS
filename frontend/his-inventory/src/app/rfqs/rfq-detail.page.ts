import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Observable } from 'rxjs';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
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
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CardModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      @if (rfq(); as r) {
        <div class="rfq-detail">
          <p-button
            severity="secondary"
            [text]="true"
            icon="pi pi-arrow-left"
            [label]="'rfqs.backToList' | translate"
            routerLink="/rfqs"
          />

          <header class="rfq-detail__header">
            <div class="rfq-detail__title-row">
              <h1>{{ r.number }}</h1>
              <p-tag [value]="'rfqStatus.' + r.status | translate" />
              <p-tag severity="secondary" [value]="'v' + r.version" />
            </div>
            @if (r.notes) {
              <p class="rfq-detail__notes">{{ r.notes }}</p>
            }
            <dl class="rfq-detail__meta">
              <dt>{{ 'rfqs.responseDue' | translate }}</dt>
              <dd>{{ r.responseDueDate ? (r.responseDueDate | date: 'yyyy-MM-dd') : '—' }}</dd>
              <dt>{{ 'common.createdAt' | translate }}</dt>
              <dd>{{ r.createdAt | date: 'medium' }}</dd>
              @if (r.sentAt) {
                <dt>{{ 'rfqs.sentAt' | translate }}</dt>
                <dd>{{ r.sentAt | date: 'medium' }}</dd>
              }
            </dl>
          </header>

          @if (permissionService.hasPermission('inventory:rfqs:write')) {
            <div class="rfq-detail__actions">
              @if (r.status === 'Draft') {
                <p-button [label]="'rfqs.send' | translate" (onClick)="act(rfqService.send(r.id))" [loading]="acting()" />
                <p-button
                  severity="secondary"
                  [outlined]="true"
                  [label]="'rfqs.cancel' | translate"
                  (onClick)="act(rfqService.cancel(r.id))"
                  [loading]="acting()"
                />
              }
              @if (r.status === 'Sent') {
                <p-button
                  severity="secondary"
                  [outlined]="true"
                  [label]="'rfqs.close' | translate"
                  (onClick)="act(rfqService.close(r.id))"
                  [loading]="acting()"
                />
              }
            </div>
          }

          <p-card>
            <ng-template #header>
              <span class="rfq-detail__card-title">{{ 'rfqs.lines' | translate }}</span>
            </ng-template>
            <p-table [value]="r.lines" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'rfqs.quantity' | translate }}</th>
                  <th>{{ 'rfqs.specNotes' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.itemCode }} — {{ line.itemName }}</td>
                  <td>{{ line.quantity }}</td>
                  <td>{{ line.specNotes || '—' }}</td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>

          <p-card>
            <ng-template #header>
              <span class="rfq-detail__card-title">{{ 'rfqs.invitedSuppliers' | translate }}</span>
            </ng-template>
            <p-table [value]="r.invitations" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'rfqs.response' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-invitation>
                <tr>
                  <td>{{ invitation.supplierCode }} — {{ invitation.supplierName }}</td>
                  <td><p-tag [value]="'rfqInvitationResponse.' + invitation.response | translate" /></td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>

          @if (comparison(); as c) {
            @if (c.rows.length > 0) {
              <p-card>
                <ng-template #header>
                  <span class="rfq-detail__card-title">{{ 'rfqs.comparison' | translate }}</span>
                </ng-template>
                <p class="rfq-detail__hint">{{ 'rfqs.comparisonHint' | translate }}</p>

                <div class="rfq-detail__comparison">
                  @for (row of c.rows; track row.rfqLineId) {
                    <div class="rfq-detail__comparison-row">
                      <h3>{{ row.itemCode }} — {{ row.itemName }} ({{ row.quantity }})</h3>
                      <p-table [value]="row.offers" styleClass="inventory-table">
                        <ng-template #header>
                          <tr>
                            <th>{{ 'rfqs.supplier' | translate }}</th>
                            <th>{{ 'rfqs.unitPrice' | translate }}</th>
                            <th>{{ 'rfqs.lineTotal' | translate }}</th>
                            <th>{{ 'rfqs.leadTime' | translate }}</th>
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
                            <td>{{ offer.unitPrice | number: '1.2-4' }} {{ offer.currency }}</td>
                            <td>{{ offer.lineTotal | number: '1.2-2' }}</td>
                            <td>{{ offer.leadTimeDays !== null ? offer.leadTimeDays : '—' }}</td>
                            <td>
                              @if (offer.onTimeDeliveryRate !== null) {
                                {{ offer.onTimeDeliveryRate }}%
                              } @else {
                                <span class="rfq-detail__muted">{{ 'rfqs.receiptsCount' | translate: { count: offer.priorReceiptCount } }}</span>
                              }
                            </td>
                            <td><p-tag [value]="'quotationAwardState.' + offer.awardState | translate" /></td>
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
              </p-card>
            }
          }

          @if (quotations().length > 0) {
            <p-card>
              <ng-template #header>
                <span class="rfq-detail__card-title">{{ 'rfqs.quotations' | translate }}</span>
              </ng-template>
              <p-table [value]="quotations()" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'rfqs.number' | translate }}</th>
                    <th>{{ 'rfqs.supplier' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th>{{ 'rfqs.validUntil' | translate }}</th>
                    <th>{{ 'rfqs.netTotal' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-q>
                  <tr>
                    <td>{{ q.number }}</td>
                    <td>{{ q.supplierName }}</td>
                    <td><p-tag [value]="'quotationStatus.' + q.status | translate" /></td>
                    <td>{{ q.validUntil ? (q.validUntil | date: 'yyyy-MM-dd') : '—' }}</td>
                    <td>{{ q.netTotal | number: '1.2-2' }} {{ q.currency }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </p-card>
          }
        </div>
      } @else if (loadError()) {
        <p class="rfq-detail__error">{{ loadError() }}</p>
      } @else {
        <p>{{ 'common.loading' | translate }}</p>
      }
    </gl-app-shell-layout>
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
