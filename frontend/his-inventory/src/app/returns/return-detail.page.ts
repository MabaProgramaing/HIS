import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {LocalizedNamePipe, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SkeletonModule } from 'primeng/skeleton';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { ReturnDisposition, ReturnTransaction, ReturnTransactionStatus } from './return.models';
import { ReturnService } from './return.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const DISPOSITION_SEVERITY: Record<ReturnDisposition, TagSeverity> = {
  ReturnToAvailable: 'success',
  Quarantine: 'warn',
  Dispose: 'danger',
  RemainBlocked: 'danger',
};

/**
 * The full record behind one return: what came back, in what condition, what was decided about it,
 * and which ledger entry that decision produced.
 *
 * The list shows enough to act on; this page exists for the question the list cannot answer — why
 * was this stock treated the way it was, and who decided. That trail is what an auditor asks for.
 */
@Component({
  selector: 'his-inventory-return-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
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
      @if (returnTransaction(); as record) {
        <his-inventory-detail-page
          [title]="record.number"
          backLink="/returns"
          [backLabel]="'returns.backToList' | translate"
        >
          <span detail-subtitle>{{ record.itemCode }} &mdash; {{ record.itemName | localizedName: record.itemArabicName }}</span>

          <ng-container detail-status>
            <p-tag [severity]="statusSeverity(record.status)" [value]="'returns.statusValue.' + record.status | translate" />
            <p-tag
              [severity]="dispositionSeverity(record.disposition)"
              [value]="'returns.dispositionValue.' + record.disposition | translate"
            />
          </ng-container>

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
              <span class="inventory-facts__label">{{ 'returns.type' | translate }}</span>
              <span class="inventory-facts__value">{{ 'returns.typeValue.' + record.returnType | translate }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'returns.condition' | translate }}</span>
              <span class="inventory-facts__value">{{ 'returns.conditionValue.' + record.condition | translate }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'recalls.lotNumber' | translate }}</span>
              <span class="inventory-facts__value">{{ record.lotNumber ?? '&mdash;' }}</span>
            </div>
          </ng-container>

          <!-- No collection to tab, so the two remaining groups stay as sections. They are the
               reason this page exists -- why the stock was treated the way it was, and the ledger
               trail an auditor asks for -- so they read better in full than behind a tab. -->
          <section class="inventory-section">
            <h2 class="inventory-section-title">{{ 'returns.whyReturned' | translate }}</h2>
            <dl class="inventory-facts inventory-facts--stacked">
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'requisitions58.reason' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.reason }}</dd>
              </div>
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'returns.evidence' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.evidenceNote ?? '&mdash;' }}</dd>
              </div>
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'returns.sourceDocument' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.sourceDocumentReference ?? '&mdash;' }}</dd>
              </div>
            </dl>
          </section>

          <section class="inventory-section">
            <h2 class="inventory-section-title">{{ 'returns.auditTrail' | translate }}</h2>
            <dl class="inventory-facts inventory-facts--stacked">
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'returns.returnedAt' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.returnedAt | date: 'medium' }}</dd>
              </div>
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'returns.postedAt' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.postedAt ? (record.postedAt | date: 'medium') : '&mdash;' }}</dd>
              </div>
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'returns.ledgerEntry' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.postedTransactionId ?? ('returns.notPostedYet' | translate) }}</dd>
              </div>
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'returns.originalIssue' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.sourceTransactionId ?? '&mdash;' }}</dd>
              </div>
              <div class="inventory-facts__item">
                <dt class="inventory-facts__label">{{ 'warehouseTransfers.detail.created' | translate }}</dt>
                <dd class="inventory-facts__value">{{ record.createdAt | date: 'medium' }}</dd>
              </div>
            </dl>
            <p class="inventory-section-hint">{{ 'returns.ledgerHint' | translate }}</p>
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
          <span class="inventory-empty__icon"><i class="pi pi-undo" aria-hidden="true"></i></span>
          <p class="inventory-empty__title">{{ 'returns.notFound' | translate }}</p>
          <a routerLink="/returns">{{ 'returns.backToList' | translate }}</a>
        </div>
      }
    </his-inventory-page>
  `,
  styleUrl: './return-detail.page.scss',
})
export class ReturnDetailPage {
  private readonly returnService = inject(ReturnService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly route = inject(ActivatedRoute);

  protected readonly returnTransaction = signal<ReturnTransaction | null>(null);
  protected readonly loading = signal(true);

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    } else {
      this.loading.set(false);
    }
  }

  protected statusSeverity(status: ReturnTransactionStatus): TagSeverity {
    return status === 'Posted' ? 'success' : status === 'Cancelled' ? 'secondary' : 'info';
  }

  protected dispositionSeverity(disposition: ReturnDisposition): TagSeverity {
    return DISPOSITION_SEVERITY[disposition];
  }

  private load(id: string): void {
    this.returnService.getById(id).subscribe({
      next: (record) => {
        this.returnTransaction.set(record);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('returns.loadError'));
        this.loading.set(false);
      },
    });
  }
}
