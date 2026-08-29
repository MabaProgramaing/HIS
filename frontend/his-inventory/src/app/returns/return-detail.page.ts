import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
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
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="return-detail">
        <p-button
          severity="secondary"
          [text]="true"
          icon="pi pi-arrow-left"
          [label]="'returns.backToList' | translate"
          routerLink="/returns"
        />

        @if (returnTransaction(); as record) {
          <header class="return-detail__header">
            <div class="return-detail__title-row">
              <h1>{{ record.number }}</h1>
              <p-tag
                [severity]="statusSeverity(record.status)"
                [value]="'returns.statusValue.' + record.status | translate"
              />
              <p-tag
                [severity]="dispositionSeverity(record.disposition)"
                [value]="'returns.dispositionValue.' + record.disposition | translate"
              />
            </div>

            <dl class="return-detail__meta">
              <dt>{{ 'common.item' | translate }}</dt>
              <dd>{{ record.itemCode }} — {{ record.itemName | localizedName: record.itemArabicName }}</dd>

              <dt>{{ 'common.quantity' | translate }}</dt>
              <dd>{{ record.quantity | number: '1.0-4' }}</dd>

              <dt>{{ 'common.warehouse' | translate }}</dt>
              <dd>{{ record.warehouseName | localizedName: record.warehouseArabicName }}</dd>

              <dt>{{ 'returns.type' | translate }}</dt>
              <dd>{{ 'returns.typeValue.' + record.returnType | translate }}</dd>

              <dt>{{ 'returns.condition' | translate }}</dt>
              <dd>{{ 'returns.conditionValue.' + record.condition | translate }}</dd>

              <dt>{{ 'recalls.lotNumber' | translate }}</dt>
              <dd>{{ record.lotNumber ?? '—' }}</dd>
            </dl>
          </header>

          <div class="return-detail__section-title">{{ 'returns.whyReturned' | translate }}</div>
          <div class="return-detail__card">
            <dl class="return-detail__meta">
              <dt>{{ 'requisitions58.reason' | translate }}</dt>
              <dd>{{ record.reason }}</dd>

              <dt>{{ 'returns.evidence' | translate }}</dt>
              <dd>{{ record.evidenceNote ?? '—' }}</dd>

              <dt>{{ 'returns.sourceDocument' | translate }}</dt>
              <dd>{{ record.sourceDocumentReference ?? '—' }}</dd>
            </dl>
          </div>

          <div class="return-detail__section-title">{{ 'returns.auditTrail' | translate }}</div>
          <div class="return-detail__card">
            <dl class="return-detail__meta">
              <dt>{{ 'returns.returnedAt' | translate }}</dt>
              <dd>{{ record.returnedAt | date: 'medium' }}</dd>

              <dt>{{ 'returns.postedAt' | translate }}</dt>
              <dd>{{ record.postedAt ? (record.postedAt | date: 'medium') : '—' }}</dd>

              <dt>{{ 'returns.ledgerEntry' | translate }}</dt>
              <dd>{{ record.postedTransactionId ?? ('returns.notPostedYet' | translate) }}</dd>

              <dt>{{ 'returns.originalIssue' | translate }}</dt>
              <dd>{{ record.sourceTransactionId ?? '—' }}</dd>

              <dt>{{ 'warehouseTransfers.detail.created' | translate }}</dt>
              <dd>{{ record.createdAt | date: 'medium' }}</dd>
            </dl>

            <p class="return-detail__hint">{{ 'returns.ledgerHint' | translate }}</p>
          </div>
        } @else if (!loading()) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-undo" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">{{ 'returns.notFound' | translate }}</p>
          </div>
        }
      </div>
    </gl-app-shell-layout>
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
