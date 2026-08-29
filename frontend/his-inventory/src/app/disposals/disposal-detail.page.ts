import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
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

      <div class="disposal-detail">
        <p-button
          severity="secondary"
          [text]="true"
          icon="pi pi-arrow-left"
          [label]="'disposals.backToList' | translate"
          routerLink="/disposals"
        />

        @if (disposal(); as record) {
          <header class="disposal-detail__header">
            <div class="disposal-detail__title-row">
              <h1>{{ record.number }}</h1>
              <p-tag
                [severity]="statusSeverity(record.status)"
                [value]="'disposals.statusValue.' + record.status | translate"
              />
            </div>

            <dl class="disposal-detail__meta">
              <dt>{{ 'common.item' | translate }}</dt>
              <dd>{{ record.itemCode }} — {{ record.itemName | localizedName: record.itemArabicName }}</dd>

              <dt>{{ 'common.quantity' | translate }}</dt>
              <dd>{{ record.quantity | number: '1.0-4' }}</dd>

              <dt>{{ 'common.warehouse' | translate }}</dt>
              <dd>{{ record.warehouseName | localizedName: record.warehouseArabicName }}</dd>

              <dt>{{ 'disposals.sourceStatus' | translate }}</dt>
              <dd>{{ 'disposals.sourceStatusValue.' + record.sourceStockStatus | translate }}</dd>

              <dt>{{ 'disposals.reason' | translate }}</dt>
              <dd>{{ 'disposals.reasonValue.' + record.reason | translate }}</dd>

              <dt>{{ 'disposals.method' | translate }}</dt>
              <dd>{{ 'disposals.methodValue.' + record.method | translate }}</dd>

              <dt>{{ 'recalls.lotNumber' | translate }}</dt>
              <dd>{{ record.lotNumber ?? '—' }}</dd>

              <dt>{{ 'disposals.estimatedValue' | translate }}</dt>
              <dd>{{ record.estimatedValue !== null ? (record.estimatedValue | number: '1.2-2') : '—' }}</dd>
            </dl>
          </header>

          <div class="disposal-detail__section-title">{{ 'disposals.justificationSection' | translate }}</div>
          <div class="disposal-detail__card">
            <dl class="disposal-detail__meta">
              <dt>{{ 'disposals.justification' | translate }}</dt>
              <dd>{{ record.justification }}</dd>

              <dt>{{ 'replenishment.notes' | translate }}</dt>
              <dd>{{ record.notes ?? '—' }}</dd>

              @if (record.rejectionReason) {
                <dt>{{ 'disposals.rejectionReason' | translate }}</dt>
                <dd>{{ record.rejectionReason }}</dd>
              }
            </dl>
          </div>

          <div class="disposal-detail__section-title">{{ 'disposals.approvalTrail' | translate }}</div>
          <div class="disposal-detail__card">
            <dl class="disposal-detail__meta">
              <dt>{{ 'disposals.requestedAt' | translate }}</dt>
              <dd>{{ record.requestedAt | date: 'medium' }}</dd>

              <dt>{{ 'disposals.approvedAt' | translate }}</dt>
              <dd>{{ record.approvedAt ? (record.approvedAt | date: 'medium') : '—' }}</dd>

              <dt>{{ 'disposals.disposedAt' | translate }}</dt>
              <dd>{{ record.disposedAt ? (record.disposedAt | date: 'medium') : '—' }}</dd>
            </dl>

            <p class="disposal-detail__hint">{{ 'disposals.approvalHint' | translate }}</p>
          </div>

          <div class="disposal-detail__section-title">{{ 'disposals.destructionEvidence' | translate }}</div>
          <div class="disposal-detail__card">
            <dl class="disposal-detail__meta">
              <dt>{{ 'disposals.certificateReference' | translate }}</dt>
              <dd>{{ record.destructionCertificateReference ?? '—' }}</dd>

              <dt>{{ 'disposals.witness' | translate }}</dt>
              <dd>{{ record.witnessedByUserId ?? '—' }}</dd>

              <dt>{{ 'returns.ledgerEntry' | translate }}</dt>
              <dd>{{ record.postedTransactionId ?? ('disposals.notDestroyedYet' | translate) }}</dd>
            </dl>

            <p class="disposal-detail__hint">{{ 'disposals.evidenceHint' | translate }}</p>
          </div>
        } @else if (!loading()) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-trash" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">{{ 'disposals.notFound' | translate }}</p>
          </div>
        }
      </div>
    </gl-app-shell-layout>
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
