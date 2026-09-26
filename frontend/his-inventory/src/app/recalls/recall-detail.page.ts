import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {LocalizedNamePipe, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { SkeletonModule } from 'primeng/skeleton';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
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
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    SkeletonModule,
    TabsModule,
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
    <his-inventory-page bare>
      @if (recall(); as record) {
        <his-inventory-detail-page
          [title]="record.number"
          backLink="/recalls"
          [backLabel]="'recalls.backToList' | translate"
        >
          <span detail-subtitle>{{ record.itemCode }} &mdash; {{ record.itemName | localizedName: record.itemArabicName }}</span>

          <ng-container detail-status>
            <p-tag [severity]="statusSeverity(record.status)" [value]="'recalls.statusValue.' + record.status | translate" />
            <p-tag
              [severity]="classificationSeverity(record.classification)"
              [value]="'recalls.classificationValue.' + record.classification | translate"
            />
          </ng-container>

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'recalls.source' | translate }}</span>
              <span class="inventory-facts__value">{{ 'recalls.sourceValue.' + record.source | translate }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'recalls.externalReference' | translate }}</span>
              <span class="inventory-facts__value">{{ record.externalReference ?? '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'recalls.announcedAt' | translate }}</span>
              <span class="inventory-facts__value">{{ record.announcedAt | date: 'medium' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'recalls.activatedAt' | translate }}</span>
              <span class="inventory-facts__value">{{ record.activatedAt ? (record.activatedAt | date: 'medium') : '&mdash;' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'recalls.closedAt' | translate }}</span>
              <span class="inventory-facts__value">{{ record.closedAt ? (record.closedAt | date: 'medium') : '&mdash;' }}</span>
            </div>
          </ng-container>

          <!-- The reason and the notice are why the recall exists, so they lead rather than sitting
               as two rows part-way down a definition list. -->
          <ng-container detail-banners>
            <p-message severity="warn" [closable]="false">{{ record.reason }}</p-message>
          </ng-container>

          @if (record.noticeText) {
            <section class="inventory-section">
              <h2 class="inventory-section-title">{{ 'recalls.noticeText' | translate }}</h2>
              <p class="recall-detail__notice">{{ record.noticeText }}</p>
            </section>
          }

          @if (impact(); as report) {
            <p-tabs value="patients">
              <!-- Affected patients leads, not blocked lots. Blocking stock is housekeeping; a
                   patient who already received a recalled lot is the reason anyone opens this page
                   in a hurry. -->
              <p-tablist>
                <p-tab value="patients">
                  {{ 'recalls.affectedPatients' | translate }}
                  @if (report.affectedPatients.length) {
                    <span class="inventory-tab-count">{{ report.affectedPatients.length }}</span>
                  }
                </p-tab>
                <p-tab value="lots">
                  {{ 'recalls.blockedLots' | translate }}
                  @if (report.blockedLots.length) {
                    <span class="inventory-tab-count">{{ report.blockedLots.length }}</span>
                  }
                </p-tab>
              </p-tablist>

              <p-tabpanels>
                <p-tabpanel value="patients">
                  <p-table [value]="report.affectedPatients" styleClass="inventory-table">
                    <ng-template #header>
                      <tr>
                        <th>{{ 'recalls.patientId' | translate }}</th>
                        <th>{{ 'recalls.lotNumber' | translate }}</th>
                        <th class="inventory-numeric">{{ 'common.quantity' | translate }}</th>
                        <th>{{ 'recalls.consumedAt' | translate }}</th>
                      </tr>
                    </ng-template>
                    <ng-template #body let-patient>
                      <tr>
                        <td>{{ patient.patientId }}</td>
                        <td class="inventory-identifier">{{ patient.lotNumber ?? '&mdash;' }}</td>
                        <td class="inventory-numeric">{{ patient.quantity | number: '1.0-4' }}</td>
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
                </p-tabpanel>

                <p-tabpanel value="lots">
                  <p-table [value]="report.blockedLots" dataKey="id" styleClass="inventory-table">
                    <ng-template #header>
                      <tr>
                        <th>{{ 'recalls.lotNumber' | translate }}</th>
                        <th class="inventory-numeric">{{ 'recalls.blocked' | translate }}</th>
                      </tr>
                    </ng-template>
                    <ng-template #body let-lot>
                      <tr>
                        <td class="inventory-identifier">{{ lot.lotNumber ?? '&mdash;' }}</td>
                        <td class="inventory-numeric">{{ lot.quantityBlocked | number: '1.0-4' }}</td>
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
                </p-tabpanel>
              </p-tabpanels>
            </p-tabs>
          }
        </his-inventory-detail-page>
      } @else if (loading()) {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      } @else {
        <div class="inventory-empty">
          <span class="inventory-empty__icon"><i class="pi pi-megaphone" aria-hidden="true"></i></span>
          <p class="inventory-empty__title">{{ 'recalls.notFound' | translate }}</p>
          <a routerLink="/recalls">{{ 'recalls.backToList' | translate }}</a>
        </div>
      }
    </his-inventory-page>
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
