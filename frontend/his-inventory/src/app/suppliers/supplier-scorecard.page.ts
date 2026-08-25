import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { SupplierScorecard } from './supplier.models';
import { SupplierService } from './supplier.service';

@Component({
  selector: 'his-inventory-supplier-scorecard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DecimalPipe,
    ButtonModule,
    CardModule,
    MessageModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="supplier-scorecard">
        <p-button
          severity="secondary"
          [text]="true"
          icon="pi pi-arrow-left"
          label="Back to Suppliers"
          routerLink="/suppliers"
        />

        @if (loading()) {
          <p class="supplier-scorecard__loading">Loading scorecard...</p>
        } @else if (scorecard(); as scorecard) {
          <header class="supplier-scorecard__header">
            <div>
              <h1>{{ scorecard.supplierName }}</h1>
              <p class="supplier-scorecard__subtitle">{{ scorecard.supplierCode }} — supplier scorecard</p>
            </div>
            <div class="supplier-scorecard__overall">
              <span class="supplier-scorecard__overall-label">Overall Score</span>
              @if (scorecard.overallScore !== null) {
                <span class="supplier-scorecard__overall-value">{{ scorecard.overallScore | number: '1.0-1' }}</span>
              } @else {
                <span class="supplier-scorecard__overall-value supplier-scorecard__overall-value--none">N/A</span>
              }
            </div>
          </header>

          <p-message severity="info" [closable]="false" styleClass="supplier-scorecard__disclaimer">
            Every criterion below is computed live from this supplier's purchase order and goods receipt
            history -- there is no stored, manually-entered, or subjective score. A criterion with too
            little history shows "Insufficient data" rather than a fabricated number.
          </p-message>

          @if (!scorecard.hasAnyCompletedActivity) {
            <p-message severity="warn" [closable]="false" styleClass="supplier-scorecard__disclaimer">
              This supplier has no completed purchase orders or goods receipts yet, so no criterion can be
              scored. This does not mean the supplier performs poorly -- it simply has not been used.
            </p-message>
          }

          <div class="supplier-scorecard__grid">
            <p-card header="Delivery Timeliness">
              @if (scorecard.deliveryTimeliness.hasSufficientData) {
                <span class="supplier-scorecard__criterion-score">{{ scorecard.deliveryTimeliness.score }}</span>
                <p class="supplier-scorecard__criterion-detail">
                  Averages {{ scorecard.deliveryTimeliness.averageDaysToDeliver | number: '1.1-1' }} days from order
                  to first receipt, across {{ scorecard.deliveryTimeliness.completedDeliveryCount }} completed
                  {{ scorecard.deliveryTimeliness.completedDeliveryCount === 1 ? 'delivery' : 'deliveries' }}.
                </p>
              } @else {
                <p-tag severity="secondary" value="Insufficient data" />
                <p class="supplier-scorecard__criterion-detail">No completed goods receipts yet for this supplier.</p>
              }
            </p-card>

            <p-card header="Order Fulfillment Completeness">
              @if (scorecard.fulfillmentCompleteness.hasSufficientData) {
                <span class="supplier-scorecard__criterion-score"
                  >{{ scorecard.fulfillmentCompleteness.fulfillmentPercent | number: '1.0-1' }}%</span
                >
                <p class="supplier-scorecard__criterion-detail">
                  Received {{ scorecard.fulfillmentCompleteness.totalReceivedQuantity }} of
                  {{ scorecard.fulfillmentCompleteness.totalOrderedQuantity }} ordered units across all purchase
                  order lines.
                </p>
              } @else {
                <p-tag severity="secondary" value="Insufficient data" />
                <p class="supplier-scorecard__criterion-detail">No purchase order lines recorded for this supplier.</p>
              }
            </p-card>

            <p-card header="Price Consistency">
              @if (scorecard.priceConsistency.hasSufficientData) {
                <span class="supplier-scorecard__criterion-score">{{ scorecard.priceConsistency.score | number: '1.0-1' }}</span>
                <p class="supplier-scorecard__criterion-detail">
                  Based on {{ scorecard.priceConsistency.itemsWithMultiplePricePoints }} item(s) with 2 or more
                  priced receipts (out of {{ scorecard.priceConsistency.itemsConsidered }} priced items total).
                </p>
              } @else {
                <p-tag severity="secondary" value="Insufficient data" />
                <p class="supplier-scorecard__criterion-detail">
                  Needs at least two priced receipts for the same item to measure price variance.
                </p>
              }
            </p-card>
          </div>
        } @else if (loadError()) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">Failed to load this scorecard</p>
            <p class="inventory-empty__subtitle">{{ loadError() }}</p>
            <p-button severity="secondary" [outlined]="true" label="Retry" (onClick)="retry()" />
          </div>
        } @else {
          <p class="supplier-scorecard__loading">Supplier not found.</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './supplier-scorecard.page.scss',
})
export class SupplierScorecardPage {
  private readonly route = inject(ActivatedRoute);
  private readonly supplierService = inject(SupplierService);
  private readonly toastService = inject(ToastService);

  protected readonly scorecard = signal<SupplierScorecard | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);

  private supplierId: string | null = null;

  constructor() {
    this.supplierId = this.route.snapshot.paramMap.get('id');

    if (!this.supplierId) {
      this.loading.set(false);
      return;
    }

    this.load(this.supplierId);
  }

  protected retry(): void {
    if (this.supplierId) {
      this.loadError.set(null);
      this.loading.set(true);
      this.load(this.supplierId);
    }
  }

  private load(supplierId: string): void {
    this.supplierService.getScorecard(supplierId).subscribe({
      next: (scorecard) => {
        this.scorecard.set(scorecard);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load supplier scorecard.');
        this.loading.set(false);
        this.loadError.set('The scorecard could not be loaded. It may not exist, or there was a network problem.');
      },
    });
  }
}
