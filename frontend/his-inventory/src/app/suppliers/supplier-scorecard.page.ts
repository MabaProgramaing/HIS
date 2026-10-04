import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { LocalizedNamePipe, ToastService, localDateKey } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { SupplierScorecard } from '../supplier-scorecards/scorecard.models';
import { ScorecardService } from '../supplier-scorecards/scorecard.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const GRADE_SEVERITY: Record<string, TagSeverity> = {
  A: 'success',
  B: 'success',
  C: 'warn',
  D: 'danger',
  E: 'danger',
};

/**
 * One supplier's scorecard over the trailing year. The same query, DTO and calculation as the
 * ranking page: this used to be a second, all-time calculation with its own three criteria, and
 * the two disagreed about the same supplier the first time one of them was fixed.
 */
@Component({
  selector: 'his-inventory-supplier-scorecard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    DecimalPipe,
    ButtonModule,
    CardModule,
    MessageModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page bare>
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
              <p class="supplier-scorecard__subtitle">
                {{ scorecard.supplierCode }} — {{ 'supplierScorecard.period' | translate: { from: periodStart, to: periodEnd } }}
              </p>
            </div>
            <div class="supplier-scorecard__overall">
              <span class="supplier-scorecard__overall-label">{{ 'supplierScorecard.overallScore' | translate }}</span>
              @if (scorecard.overallScore !== null) {
                <span class="supplier-scorecard__overall-value">
                  <p-tag [severity]="gradeSeverity(scorecard.grade)" [value]="scorecard.grade ?? ''" />
                  {{ scorecard.overallScore | number: '1.0-1' }}
                </span>
              } @else {
                <span class="supplier-scorecard__overall-value supplier-scorecard__overall-value--none">{{ 'scorecards.unrated' | translate }}</span>
              }
            </div>
          </header>

          <p-message severity="info" [closable]="false" styleClass="supplier-scorecard__disclaimer">
            {{ 'scorecards.methodHint' | translate }}
          </p-message>

          @if (scorecard.ordersPlaced === 0) {
            <p-message severity="warn" [closable]="false" styleClass="supplier-scorecard__disclaimer">
              {{ 'supplierScorecard.noActivityWarning' | translate }}
            </p-message>
          }

          <div class="supplier-scorecard__grid">
            <p-card [header]="'scorecards.onTime' | translate">
              @if (scorecard.onTimeDeliveryPercent !== null) {
                <span class="supplier-scorecard__criterion-score">{{ percent(scorecard.onTimeDeliveryPercent) }}</span>
                <p class="supplier-scorecard__criterion-detail">
                  {{ 'supplierScorecard.onTimeDetail' | translate: { onTime: scorecard.deliveriesOnTime, late: scorecard.deliveriesLate } }}
                  @if (scorecard.averageDelayDays !== null) {
                    {{ 'scorecards.avgDelay' | translate: { days: (scorecard.averageDelayDays | number: '1.0-1') } }}
                  }
                </p>
              } @else {
                <p-tag severity="secondary" [value]="'supplierScorecard.insufficientData' | translate" />
                <p class="supplier-scorecard__criterion-detail">{{ 'supplierScorecard.noReceiptsYet' | translate }}</p>
              }
            </p-card>

            <p-card [header]="'scorecards.quality' | translate">
              @if (scorecard.qualityAcceptancePercent !== null) {
                <span class="supplier-scorecard__criterion-score">{{ percent(scorecard.qualityAcceptancePercent) }}</span>
                <p class="supplier-scorecard__criterion-detail">
                  {{ 'supplierScorecard.qualityDetail' | translate: { inspected: (scorecard.quantityInspected | number: '1.0-2'), rejected: (scorecard.quantityRejected | number: '1.0-2') } }}
                </p>
              } @else {
                <p-tag severity="secondary" [value]="'supplierScorecard.insufficientData' | translate" />
                <p class="supplier-scorecard__criterion-detail">{{ 'supplierScorecard.noInspectionsYet' | translate }}</p>
              }
            </p-card>

            <p-card [header]="'scorecards.fillRate' | translate">
              @if (scorecard.fillRatePercent !== null) {
                <span class="supplier-scorecard__criterion-score">{{ percent(scorecard.fillRatePercent) }}</span>
                <p class="supplier-scorecard__criterion-detail">
                  {{ 'supplierScorecard.fillRateDetail' | translate: { received: (scorecard.quantityReceived | number: '1.0-2'), ordered: (scorecard.quantityOrdered | number: '1.0-2') } }}
                </p>
              } @else {
                <p-tag severity="secondary" [value]="'supplierScorecard.insufficientData' | translate" />
                <p class="supplier-scorecard__criterion-detail">{{ 'supplierScorecard.noPoLines' | translate }}</p>
              }
            </p-card>

            <p-card [header]="'scorecards.problems' | translate">
              <div class="supplier-scorecard__problems">
                @if (scorecard.coldChainFailures > 0) {
                  <p-tag severity="danger" [value]="'scorecards.coldChain' | translate: { count: scorecard.coldChainFailures }" />
                }
                @if (scorecard.receiptsWithDiscrepancies > 0) {
                  <p-tag severity="warn" [value]="'scorecards.discrepancies' | translate: { count: scorecard.receiptsWithDiscrepancies }" />
                }
                @if (scorecard.openSupplierReturns > 0) {
                  <p-tag severity="warn" [value]="'scorecards.openReturns' | translate: { count: scorecard.openSupplierReturns }" />
                }
                @if (scorecard.coldChainFailures === 0 && scorecard.receiptsWithDiscrepancies === 0 && scorecard.openSupplierReturns === 0) {
                  <p class="supplier-scorecard__criterion-detail">{{ 'supplierScorecard.noProblems' | translate }}</p>
                }
              </div>
              <p class="supplier-scorecard__criterion-detail">
                {{ 'supplierScorecard.ordersDetail' | translate: { received: scorecard.ordersReceived, placed: scorecard.ordersPlaced } }}
              </p>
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
    </his-inventory-page>
  `,
  styleUrl: './supplier-scorecard.page.scss',
})
export class SupplierScorecardPage {
  private readonly route = inject(ActivatedRoute);
  private readonly scorecardService = inject(ScorecardService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly scorecard = signal<SupplierScorecard | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);

  protected readonly periodEnd = localDateKey();
  protected readonly periodStart = oneYearBefore(this.periodEnd);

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

  protected gradeSeverity(grade: string | null): TagSeverity {
    return grade ? (GRADE_SEVERITY[grade] ?? 'secondary') : 'secondary';
  }

  /** An unmeasured ratio reads as a dash, never as zero. */
  protected percent(value: number | null): string {
    return value === null ? '—' : `${value.toFixed(1)}%`;
  }

  private load(supplierId: string): void {
    this.scorecardService
      .get({ periodStart: this.periodStart, periodEnd: this.periodEnd, supplierId })
      .subscribe({
        next: (report) => {
          // The report is filtered to this supplier; an inactive or unknown one comes back empty.
          this.scorecard.set(report.scorecards[0] ?? null);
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

function oneYearBefore(isoDate: string): string {
  // Parsed as a local date: a bare "yyyy-MM-dd" is UTC midnight to the Date constructor.
  const date = new Date(`${isoDate}T00:00:00`);
  date.setFullYear(date.getFullYear() - 1);
  return localDateKey(date);
}
