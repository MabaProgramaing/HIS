import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { DataTableComponent, LocalizedNamePipe, ToastService, type DataTableColumn } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { SkeletonModule } from 'primeng/skeleton';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import {
  ProductRecall, ProductRecallLot, ProductRecallStatus, RecallAffectedPatient, RecallClassification, RecallImpact,
} from './recall.models';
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
  // DecimalPipe and DatePipe are also injected directly for the two tables' `columns()` cell
  // callbacks, so they need their own providers rather than riding along as template imports alone.
  providers: [DatePipe, DecimalPipe],
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    SkeletonModule,
    TabsModule,
    DatePipe,
    ButtonModule,
    MessageModule,
    DataTableComponent,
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
                  <gl-data-table [items]="report.affectedPatients" [columns]="patientColumns()" [lazy]="false" />
                </p-tabpanel>

                <p-tabpanel value="lots">
                  <gl-data-table [items]="report.blockedLots" [columns]="lotColumns()" [lazy]="false" [rowKey]="'id'" />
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
  private readonly datePipe = inject(DatePipe);
  private readonly decimal = inject(DecimalPipe);

  protected readonly recall = signal<ProductRecall | null>(null);
  protected readonly impact = signal<RecallImpact | null>(null);
  protected readonly loading = signal(true);

  protected readonly patientColumns = computed<DataTableColumn<RecallAffectedPatient>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'patientId', header: this.translate.instant('recalls.patientId'), alwaysVisible: true, cell: (row) => row.patientId },
      { key: 'lotNumber', header: this.translate.instant('recalls.lotNumber'), cell: (row) => row.lotNumber ?? '—' },
      { key: 'quantity', header: this.translate.instant('common.quantity'), cell: (row) => this.decimal.transform(row.quantity, '1.0-4') ?? '' },
      { key: 'consumedAt', header: this.translate.instant('recalls.consumedAt'), cell: (row) => this.datePipe.transform(row.consumedAt, 'short') ?? '' },
    ];
  });

  protected readonly lotColumns = computed<DataTableColumn<ProductRecallLot>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'lotNumber', header: this.translate.instant('recalls.lotNumber'), alwaysVisible: true, cell: (row) => row.lotNumber ?? '—' },
      { key: 'blocked', header: this.translate.instant('recalls.blocked'), cell: (row) => this.decimal.transform(row.quantityBlocked, '1.0-4') ?? '' },
    ];
  });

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
