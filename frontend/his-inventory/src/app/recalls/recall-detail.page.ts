import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { ProductRecall, ProductRecallStatus, RecallClassification, RecallImpact } from './recall.models';
import { RecallService } from './recall.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const STATUS_SEVERITY: Record<ProductRecallStatus, TagSeverity> = {
  Draft: 'secondary',
  Active: 'danger',
  Closed: 'success',
  Cancelled: 'secondary',
};

const CLASSIFICATION_SEVERITY: Record<RecallClassification, TagSeverity> = {
  ClassI: 'danger',
  ClassII: 'warn',
  ClassIII: 'info',
};

/**
 * One recall, with both halves of what it means: the batches pulled off the shelf, and the patients
 * who already received them.
 *
 * The impact report belongs here rather than in a dialog on the list. It is the part of a recall
 * somebody has to work through — names to contact, batches to chase — not something to glance at and
 * dismiss.
 */
@Component({
  selector: 'his-inventory-recall-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    RouterLink,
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

      <div class="recall-detail">
        <p-button
          severity="secondary"
          [text]="true"
          icon="pi pi-arrow-left"
          [label]="'recalls.backToList' | translate"
          routerLink="/recalls"
        />

        @if (recall(); as record) {
          <header class="recall-detail__header">
            <div class="recall-detail__title-row">
              <h1>{{ record.number }}</h1>
              <p-tag
                [severity]="statusSeverity(record.status)"
                [value]="'recalls.statusValue.' + record.status | translate"
              />
              <p-tag
                [severity]="classificationSeverity(record.classification)"
                [value]="'recalls.classificationValue.' + record.classification | translate"
              />
            </div>

            <dl class="recall-detail__meta">
              <dt>{{ 'common.item' | translate }}</dt>
              <dd>{{ record.itemCode }} — {{ record.itemName | localizedName: record.itemArabicName }}</dd>

              <dt>{{ 'recalls.source' | translate }}</dt>
              <dd>{{ 'recalls.sourceValue.' + record.source | translate }}</dd>

              <dt>{{ 'recalls.externalReference' | translate }}</dt>
              <dd>{{ record.externalReference ?? '—' }}</dd>

              <dt>{{ 'requisitions58.reason' | translate }}</dt>
              <dd>{{ record.reason }}</dd>

              <dt>{{ 'recalls.announcedAt' | translate }}</dt>
              <dd>{{ record.announcedAt | date: 'medium' }}</dd>

              <dt>{{ 'recalls.activatedAt' | translate }}</dt>
              <dd>{{ record.activatedAt ? (record.activatedAt | date: 'medium') : '—' }}</dd>

              <dt>{{ 'recalls.closedAt' | translate }}</dt>
              <dd>{{ record.closedAt ? (record.closedAt | date: 'medium') : '—' }}</dd>
            </dl>

            @if (record.noticeText) {
              <div class="recall-detail__card">
                <div class="recall-detail__section-title">{{ 'recalls.noticeText' | translate }}</div>
                <p>{{ record.noticeText }}</p>
              </div>
            }
          </header>

          @if (impact(); as report) {
            <p-message severity="warn" [closable]="false">
              {{ 'recalls.impactHint' | translate }}
            </p-message>

            <div class="recall-detail__section-title">{{ 'recalls.blockedLots' | translate }}</div>
            <div class="recall-detail__card">
              <p-table [value]="report.blockedLots" dataKey="id" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'recalls.lotNumber' | translate }}</th>
                    <th>{{ 'recalls.blocked' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-lot>
                  <tr>
                    <td>{{ lot.lotNumber ?? '—' }}</td>
                    <td>{{ lot.quantityBlocked | number: '1.0-4' }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="2">
                      <div class="inventory-empty">
                        <p class="inventory-empty__title">{{ 'recalls.noBlockedLots' | translate }}</p>
                      </div>
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            </div>

            <div class="recall-detail__section-title">
              {{ 'recalls.affectedPatients' | translate }} ({{ report.affectedPatients.length }})
            </div>
            <div class="recall-detail__card">
              <p-table [value]="report.affectedPatients" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'recalls.patientId' | translate }}</th>
                    <th>{{ 'recalls.lotNumber' | translate }}</th>
                    <th>{{ 'common.quantity' | translate }}</th>
                    <th>{{ 'recalls.consumedAt' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-patient>
                  <tr>
                    <td>{{ patient.patientId }}</td>
                    <td>{{ patient.lotNumber ?? '—' }}</td>
                    <td>{{ patient.quantity | number: '1.0-4' }}</td>
                    <td>{{ patient.consumedAt | date: 'short' }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="4">
                      <div class="inventory-empty">
                        <span class="inventory-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                        <p class="inventory-empty__title">{{ 'recalls.noAffectedPatients' | translate }}</p>
                      </div>
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            </div>
          }
        } @else if (!loading()) {
          <div class="inventory-empty">
            <span class="inventory-empty__icon"><i class="pi pi-megaphone" aria-hidden="true"></i></span>
            <p class="inventory-empty__title">{{ 'recalls.notFound' | translate }}</p>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './recall-detail.page.scss',
})
export class RecallDetailPage {
  private readonly recallService = inject(RecallService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly route = inject(ActivatedRoute);

  protected readonly recall = signal<ProductRecall | null>(null);
  protected readonly impact = signal<RecallImpact | null>(null);
  protected readonly loading = signal(true);

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {
      this.load(id);
    } else {
      this.loading.set(false);
    }
  }

  protected statusSeverity(status: ProductRecallStatus): TagSeverity {
    return STATUS_SEVERITY[status];
  }

  protected classificationSeverity(classification: RecallClassification): TagSeverity {
    return CLASSIFICATION_SEVERITY[classification];
  }

  private load(id: string): void {
    this.recallService.getById(id).subscribe({
      next: (record) => {
        this.recall.set(record);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('recalls.loadError'));
        this.loading.set(false);
      },
    });

    // Loaded alongside rather than on demand: the impact is the reason to open a recall at all.
    this.recallService.getImpact(id).subscribe({
      next: (report) => this.impact.set(report),
      error: () => this.toastService.error(this.translate.instant('recalls.impactError')),
    });
  }
}
