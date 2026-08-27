import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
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
    TranslatePipe,
    LocalizedNamePipe,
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
          [label]="'supplierScorecard.back' | translate"
          routerLink="/suppliers"
        />

        @if (loading()) {
          <p class="supplier-scorecard__loading">{{ 'supplierScorecard.loading' | translate }}</p>
        } @else if (scorecard(); as scorecard) {
          <header class="supplier-scorecard__header">
            <div>
              <h1>{{ scorecard.supplierName | localizedName: scorecard.supplierArabicName }}</h1>
              <p class="supplier-scorecard__subtitle">{{ scorecard.supplierCode }} — {{ 'supplierScorecard.subtitleSuffix' | translate }}</p>
            </div>
            <div class="supplier-scorecard__overall">
              <span class="supplier-scorecard__overall-label">{{ 'supplierScorecard.overallScore' | translate }}</span>
              @if (scorecard.overallScore !== null) {
                <span class="supplier-scorecard__overall-value">{{ scorecard.overallScore | number: '1.0-1' }}</span>
              } @else {
                <span class="supplier-scorecard__overall-value supplier-scorecard__overall-value--none">{{ 'supplierScorecard.notAvailable' | translate }}</span>
              }
            </div>
          </header>

          <p-message severity="info" [closable]="false" styleClass="supplier-scorecard__disclaimer">
            {{ 'supplierScorecard.disclaimer' | translate }}
          </p-message>

          @if (!scorecard.hasAnyCompletedActivity) {
            <p-message severity="warn" [closable]="false" styleClass="supplier-scorecard__disclaimer">
              {{ 'supplierScorecard.noActivityWarning' | translate }}
            </p-message>
          }

          <div class="supplier-scorecard__grid">
            <p-card [header]="'supplierScorecard.deliveryTimeliness' | translate">
              @if (scorecard.deliveryTimeliness.hasSufficientData) {
                <span class="supplier-scorecard__criterion-score">{{ scorecard.deliveryTimeliness.score }}</span>
                <p class="supplier-scorecard__criterion-detail">
                  {{ 'supplierScorecard.averagesDaysPrefix' | translate }}
                  {{ scorecard.deliveryTimeliness.averageDaysToDeliver | number: '1.1-1' }}
                  {{ 'supplierScorecard.averagesDaysMiddle' | translate }}
                  {{ scorecard.deliveryTimeliness.completedDeliveryCount }}
                  {{
                    (scorecard.deliveryTimeliness.completedDeliveryCount === 1
                      ? 'supplierScorecard.delivery'
                      : 'supplierScorecard.deliveries'
                    ) | translate
                  }}.
                </p>
              } @else {
                <p-tag severity="secondary" [value]="'supplierScorecard.insufficientData' | translate" />
                <p class="supplier-scorecard__criterion-detail">{{ 'supplierScorecard.noReceiptsYet' | translate }}</p>
              }
            </p-card>

            <p-card [header]="'supplierScorecard.fulfillmentCompleteness' | translate">
              @if (scorecard.fulfillmentCompleteness.hasSufficientData) {
                <span class="supplier-scorecard__criterion-score"
                  >{{ scorecard.fulfillmentCompleteness.fulfillmentPercent | number: '1.0-1' }}%</span
                >
                <p class="supplier-scorecard__criterion-detail">
                  {{ 'supplierScorecard.receivedPrefix' | translate }}
                  {{ scorecard.fulfillmentCompleteness.totalReceivedQuantity }}
                  {{ 'supplierScorecard.receivedOf' | translate }}
                  {{ scorecard.fulfillmentCompleteness.totalOrderedQuantity }}
                  {{ 'supplierScorecard.receivedSuffix' | translate }}
                </p>
              } @else {
                <p-tag severity="secondary" [value]="'supplierScorecard.insufficientData' | translate" />
                <p class="supplier-scorecard__criterion-detail">{{ 'supplierScorecard.noPoLines' | translate }}</p>
              }
            </p-card>

            <p-card [header]="'supplierScorecard.priceConsistency' | translate">
              @if (scorecard.priceConsistency.hasSufficientData) {
                <span class="supplier-scorecard__criterion-score">{{ scorecard.priceConsistency.score | number: '1.0-1' }}</span>
                <p class="supplier-scorecard__criterion-detail">
                  {{ 'supplierScorecard.basedOnPrefix' | translate }}
                  {{ scorecard.priceConsistency.itemsWithMultiplePricePoints }}
                  {{ 'supplierScorecard.basedOnMiddle' | translate }}
                  {{ scorecard.priceConsistency.itemsConsidered }}
                  {{ 'supplierScorecard.basedOnSuffix' | translate }}
                </p>
              } @else {
                <p-tag severity="secondary" [value]="'supplierScorecard.insufficientData' | translate" />
                <p class="supplier-scorecard__criterion-detail">
                  {{ 'supplierScorecard.needsTwoReceipts' | translate }}
                </p>
              }
            </p-card>
          </div>
        } @else if (loadError()) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">{{ 'supplierScorecard.loadFailedTitle' | translate }}</p>
            <p class="inventory-empty__subtitle">{{ loadError() }}</p>
            <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="retry()" />
          </div>
        } @else {
          <p class="supplier-scorecard__loading">{{ 'supplierScorecard.supplierNotFound' | translate }}</p>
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
  private readonly translate = inject(TranslateService);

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
        this.toastService.error(this.translate.instant('supplierScorecard.loadErrorToast'));
        this.loading.set(false);
        this.loadError.set(this.translate.instant('supplierScorecard.loadErrorDetail'));
      },
    });
  }
}
