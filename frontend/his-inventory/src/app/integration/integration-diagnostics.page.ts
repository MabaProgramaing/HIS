import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { DataTableCellDirective, DataTableComponent, ToastService, type DataTableColumn } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { ExternalProcessReferenceSummary, IntegrationDiagnostics, OutboxMessageSummary } from './integration.models';
import { IntegrationService } from './integration.service';

/**
 * P45: read-only view of the Inventory integration boundary (spec §40) — the transactional outbox
 * backlog, failed events awaiting retry, and the links from Inventory documents to shared workflow
 * instances. Admin-only (`inventory:integration:read`).
 */
@Component({
  selector: 'his-inventory-integration-diagnostics-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    InventoryPageComponent,
    DataTableCellDirective,
    DataTableComponent,
    ButtonModule,
    TabsModule,
    TagModule,
    TranslatePipe,
  ],
  // DatePipe is used from the columns() cell callbacks now (not the template).
  providers: [DatePipe],
  template: `
    <his-inventory-page [title]="'integrationDiagnostics.title' | translate"
      [subtitle]="'integrationDiagnostics.subtitle' | translate"
    >
      <p-button
          actions icon="pi pi-refresh" [label]="'common.refresh' | translate" [text]="true" (onClick)="load()" />

        @if (diagnostics(); as d) {
          <div class="integration-diagnostics__kpis">
            <div class="integration-diagnostics__kpi">
              <span class="integration-diagnostics__kpi-value">{{ d.pendingCount }}</span>
              <span class="integration-diagnostics__kpi-label">{{ 'integrationDiagnostics.pending' | translate }}</span>
            </div>
            <div class="integration-diagnostics__kpi" [class.integration-diagnostics__kpi--danger]="d.failedCount > 0">
              <span class="integration-diagnostics__kpi-value">{{ d.failedCount }}</span>
              <span class="integration-diagnostics__kpi-label">{{ 'integrationDiagnostics.failed' | translate }}</span>
            </div>
            <div class="integration-diagnostics__kpi">
              <span class="integration-diagnostics__kpi-value">{{ d.publishedCount }}</span>
              <span class="integration-diagnostics__kpi-label">{{ 'integrationDiagnostics.published' | translate }}</span>
            </div>
          </div>

          <p-tabs value="outbox">
            <p-tablist>
              <p-tab value="outbox">{{ 'integrationDiagnostics.recentOutbox' | translate }}</p-tab>
              <p-tab value="failed">{{ 'integrationDiagnostics.failedOutbox' | translate }}</p-tab>
              <p-tab value="references">{{ 'integrationDiagnostics.externalProcesses' | translate }}</p-tab>
            </p-tablist>
            <p-tabpanels>
              <p-tabpanel value="outbox">
                <gl-data-table [items]="d.recentOutbox" [columns]="outboxColumns()" [lazy]="false" [rowKey]="'eventId'">
                  <ng-template glCell="status" let-row>
                    <p-tag
                      [severity]="row.status === 'Published' ? 'success' : row.status === 'Failed' ? 'danger' : 'warn'"
                      [value]="row.status"
                    />
                  </ng-template>
                </gl-data-table>
              </p-tabpanel>

              <p-tabpanel value="failed">
                <gl-data-table [items]="d.failedOutbox" [columns]="failedOutboxColumns()" [lazy]="false" [rowKey]="'eventId'" />
              </p-tabpanel>

              <p-tabpanel value="references">
                <gl-data-table [items]="d.externalProcessReferences" [columns]="referenceColumns()" [lazy]="false" [rowKey]="'id'" />
              </p-tabpanel>
            </p-tabpanels>
          </p-tabs>
        } @else if (loadError()) {
          <p class="integration-diagnostics__error">{{ loadError() }}</p>
        } @else {
          <p>{{ 'common.loading' | translate }}</p>
        }
      </his-inventory-page>
  `,
  styleUrl: './integration-diagnostics.page.scss',
})
export class IntegrationDiagnosticsPage {
  private readonly integrationService = inject(IntegrationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);

  protected readonly diagnostics = signal<IntegrationDiagnostics | null>(null);
  protected readonly loadError = signal<string | null>(null);

  protected readonly outboxColumns = computed<DataTableColumn<OutboxMessageSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'eventType', header: this.translate.instant('integrationDiagnostics.eventType'), alwaysVisible: true, cell: (row) => row.eventType },
      { key: 'aggregateType', header: this.translate.instant('integrationDiagnostics.aggregate'), cell: (row) => row.aggregateType },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'attemptCount', header: this.translate.instant('integrationDiagnostics.attempts'), cell: (row) => String(row.attemptCount) },
      { key: 'occurredAt', header: this.translate.instant('integrationDiagnostics.occurredAt'), cell: (row) => this.datePipe.transform(row.occurredAt, 'medium') ?? '' },
    ];
  });

  protected readonly failedOutboxColumns = computed<DataTableColumn<OutboxMessageSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'eventType', header: this.translate.instant('integrationDiagnostics.eventType'), alwaysVisible: true, cell: (row) => row.eventType },
      { key: 'attemptCount', header: this.translate.instant('integrationDiagnostics.attempts'), cell: (row) => String(row.attemptCount) },
      {
        key: 'lastAttemptAt',
        header: this.translate.instant('integrationDiagnostics.lastAttemptAt'),
        cell: (row) => (row.lastAttemptAt ? (this.datePipe.transform(row.lastAttemptAt, 'medium') ?? '') : ''),
      },
      { key: 'error', header: this.translate.instant('integrationDiagnostics.error'), cell: (row) => row.error || '—' },
    ];
  });

  protected readonly referenceColumns = computed<DataTableColumn<ExternalProcessReferenceSummary>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'inventoryEntityType', header: this.translate.instant('integrationDiagnostics.entityType'), alwaysVisible: true, cell: (row) => row.inventoryEntityType },
      { key: 'processCode', header: this.translate.instant('integrationDiagnostics.processCode'), cell: (row) => row.processCode },
      { key: 'status', header: this.translate.instant('common.status'), cell: (row) => row.status },
      { key: 'linkedAt', header: this.translate.instant('integrationDiagnostics.linkedAt'), cell: (row) => this.datePipe.transform(row.linkedAt, 'medium') ?? '' },
      {
        key: 'outcomeAt',
        header: this.translate.instant('integrationDiagnostics.outcomeAt'),
        cell: (row) => (row.outcomeAt ? (this.datePipe.transform(row.outcomeAt, 'medium') ?? '') : '—'),
      },
    ];
  });

  constructor() {
    this.load();
  }

  protected load(): void {
    this.integrationService.getDiagnostics().subscribe({
      next: (d) => {
        this.diagnostics.set(d);
        this.loadError.set(null);
      },
      error: () => {
        this.toastService.error(this.translate.instant('integrationDiagnostics.loadError'));
        this.loadError.set(this.translate.instant('integrationDiagnostics.loadError'));
      },
    });
  }
}
