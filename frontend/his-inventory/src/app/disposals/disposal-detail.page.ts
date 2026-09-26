import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {LocalizedNamePipe, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { SkeletonModule } from 'primeng/skeleton';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { DisposalRequest, DisposalRequestStatus } from './disposal.models';
import { DisposalService } from './disposal.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<DisposalRequestStatus, TagSeverity> = {
  Draft: 'secondary',
  Submitted: 'info',
  PendingExternalApproval: 'info',
  Approved: 'warn',
  Disposed: 'danger',
  Rejected: 'secondary',
  Cancelled: 'secondary',
};

/**
 * The authorisation trail behind a destruction: who asked, who approved, who destroyed it, who
 * witnessed, and against which certificate.
 *
 * Disposal is the one movement with no reversing entry, so this page is where the evidence lives.
 * A list row can say stock was destroyed; only this can say it was destroyed properly.
 */
@Component({
  selector: 'his-inventory-disposal-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    MessageModule,
    SkeletonModule,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page bare>
      @if (disposal(); as record) {
        <his-inventory-detail-page
          [title]="record.number"
          backLink="/disposals"
          [backLabel]="'disposals.backToList' | translate"
        >
          <span detail-subtitle>{{ record.itemCode }} &mdash; {{ record.itemName | localizedName: record.itemArabicName }}</span>

          <p-tag
            detail-status
            [severity]="statusSeverity(record.status)"
            [value]="'disposals.statusValue.' + record.status | translate"
          />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.quantity' | translate }}</span>
              <span class="inventory-facts__value">{{ record.quantity | number: '1.0-4' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.warehouse' | translate }}</span>
              <span class="inventory-facts__value">{{ record.warehouseName | localizedName: record.warehouseArabicName }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'disposals.reason' | translate }}</span>
              <span class="inventory-facts__value">{{ 'disposals.reasonValue.' + record.reason | translate }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'disposals.method' | translate }}</span>
              <span class="inventory-facts__value">{{ 'disposals.methodValue.' + record.method | translate }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'disposals.sourceStatus' | translate }}</span>
              <span class="inventory-facts__value">{{ 'disposals.sourceStatusValue.' + record.sourceStockStatus | translate }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'recalls.lotNumber' | translate }}</span>
              <span class="inventory-facts__value">{{ record.lotNumber ?? '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'disposals.estimatedValue' | translate }}</span>
              <span class="inventory-facts__value">
                {{ record.estimatedValue !== null ? (record.estimatedValue | number: '1.2-2') : '&mdash;' }}
              </span>
            </div>
          </ng-container>

          <ng-container detail-banners>
            @if (record.rejectionReason) {
              <p-message severity="error" [closable]="false">
                {{ 'disposals.rejectionReason' | translate }}: {{ record.rejectionReason }}
              </p-message>
            }
          </ng-container>

          <!-- Disposal is the one movement with no reversing entry, so the evidence is the point of
               the page and stays in full view rather than behind a tab. -->
          <section class="inventory-section">
            <h2 class="inventory-section-title">{{ 'disposals.justificationSection' | translate }}</h2>
            <dl class="inventory-facts inventory-facts--stacked">
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'disposals.justification' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.justification }}</dd>
              </div>
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'replenishment.notes' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.notes ?? '&mdash;' }}</dd>
              </div>
            </dl>
          </section>

          <section class="inventory-section">
            <h2 class="inventory-section-title">{{ 'disposals.approvalTrail' | translate }}</h2>
            <dl class="inventory-facts inventory-facts--stacked">
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'disposals.requestedAt' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.requestedAt | date: 'medium' }}</dd>
              </div>
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'disposals.approvedAt' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.approvedAt ? (record.approvedAt | date: 'medium') : '&mdash;' }}</dd>
              </div>
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'disposals.disposedAt' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.disposedAt ? (record.disposedAt | date: 'medium') : '&mdash;' }}</dd>
              </div>
            </dl>
            <p class="inventory-section-hint">{{ 'disposals.approvalHint' | translate }}</p>
          </section>

          <section class="inventory-section">
            <h2 class="inventory-section-title">{{ 'disposals.destructionEvidence' | translate }}</h2>
            <dl class="inventory-facts inventory-facts--stacked">
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'disposals.certificateReference' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.destructionCertificateReference ?? '&mdash;' }}</dd>
              </div>
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'disposals.witness' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.witnessedByUserId ?? '&mdash;' }}</dd>
              </div>
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'returns.ledgerEntry' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.postedTransactionId ?? ('disposals.notDestroyedYet' | translate) }}</dd>
              </div>
            </dl>
            <p class="inventory-section-hint">{{ 'disposals.evidenceHint' | translate }}</p>
          </section>
        </his-inventory-detail-page>
      } @else if (loading()) {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="16rem" />
        </div>
      } @else {
        <div class="inventory-empty">
          <span class="inventory-empty__icon"><i class="pi pi-trash" aria-hidden="true"></i></span>
          <p class="inventory-empty__title">{{ 'disposals.notFound' | translate }}</p>
          <a routerLink="/disposals">{{ 'disposals.backToList' | translate }}</a>
        </div>
      }
    </his-inventory-page>
  `,
  styleUrl: './disposal-detail.page.scss',
})
export class DisposalDetailPage {
  private readonly disposalService = inject(DisposalService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly route = inject(ActivatedRoute);

  protected readonly disposal = signal<DisposalRequest | null>(null);
  protected readonly loading = signal(true);

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    } else {
      this.loading.set(false);
    }
  }

  protected statusSeverity(status: DisposalRequestStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  private load(id: string): void {
    this.disposalService.getById(id).subscribe({
      next: (record) => {
        this.disposal.set(record);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('disposals.loadError'));
        this.loading.set(false);
      },
    });
  }
}
