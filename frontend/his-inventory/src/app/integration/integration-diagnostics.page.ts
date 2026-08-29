import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { IntegrationDiagnostics } from './integration.models';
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
    AppShellLayoutComponent,
    InventoryNavComponent,
    DatePipe,
    ButtonModule,
    TableModule,
    TabsModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="integration-diagnostics">
        <header class="integration-diagnostics__header">
          <div>
            <h1>{{ 'integrationDiagnostics.title' | translate }}</h1>
            <p class="integration-diagnostics__subtitle">{{ 'integrationDiagnostics.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [label]="'common.refresh' | translate" [text]="true" (onClick)="load()" />
        </header>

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
                <p-table [value]="d.recentOutbox" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'integrationDiagnostics.eventType' | translate }}</th>
                      <th>{{ 'integrationDiagnostics.aggregate' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th>{{ 'integrationDiagnostics.attempts' | translate }}</th>
                      <th>{{ 'integrationDiagnostics.occurredAt' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>{{ row.eventType }}</td>
                      <td>{{ row.aggregateType }}</td>
                      <td>
                        <p-tag
                          [severity]="row.status === 'Published' ? 'success' : row.status === 'Failed' ? 'danger' : 'warn'"
                          [value]="row.status"
                        />
                      </td>
                      <td>{{ row.attemptCount }}</td>
                      <td>{{ row.occurredAt | date: 'medium' }}</td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="5">
                      <div class="inventory-empty">
                        <span class="inventory-empty__icon"><i class="pi pi-inbox" aria-hidden="true"></i></span>
                        <p class="inventory-empty__title">{{ 'integrationDiagnostics.emptyBacklogTitle' | translate }}</p>
                        <p class="inventory-empty__subtitle">{{ 'integrationDiagnostics.emptyBacklogSubtitle' | translate }}</p>
                      </div>
                    </td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-tabpanel>

              <p-tabpanel value="failed">
                <p-table [value]="d.failedOutbox" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'integrationDiagnostics.eventType' | translate }}</th>
                      <th>{{ 'integrationDiagnostics.attempts' | translate }}</th>
                      <th>{{ 'integrationDiagnostics.lastAttemptAt' | translate }}</th>
                      <th>{{ 'integrationDiagnostics.error' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>{{ row.eventType }}</td>
                      <td>{{ row.attemptCount }}</td>
                      <td>{{ row.lastAttemptAt | date: 'medium' }}</td>
                      <td class="integration-diagnostics__error">{{ row.error || '—' }}</td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="4">
                      <div class="inventory-empty">
                        <span class="inventory-empty__icon"><i class="pi pi-check-circle" aria-hidden="true"></i></span>
                        <p class="inventory-empty__title">{{ 'integrationDiagnostics.noFailed' | translate }}</p>
                        <p class="inventory-empty__subtitle">{{ 'integrationDiagnostics.noFailedSubtitle' | translate }}</p>
                      </div>
                    </td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-tabpanel>

              <p-tabpanel value="references">
                <p-table [value]="d.externalProcessReferences" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'integrationDiagnostics.entityType' | translate }}</th>
                      <th>{{ 'integrationDiagnostics.processCode' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th>{{ 'integrationDiagnostics.linkedAt' | translate }}</th>
                      <th>{{ 'integrationDiagnostics.outcomeAt' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-row>
                    <tr>
                      <td>{{ row.inventoryEntityType }}</td>
                      <td>{{ row.processCode }}</td>
                      <td>{{ row.status }}</td>
                      <td>{{ row.linkedAt | date: 'medium' }}</td>
                      <td>{{ row.outcomeAt ? (row.outcomeAt | date: 'medium') : '—' }}</td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="5">
                      <div class="inventory-empty">
                        <span class="inventory-empty__icon"><i class="pi pi-link" aria-hidden="true"></i></span>
                        <p class="inventory-empty__title">{{ 'integrationDiagnostics.emptyReferencesTitle' | translate }}</p>
                        <p class="inventory-empty__subtitle">{{ 'integrationDiagnostics.emptyReferencesSubtitle' | translate }}</p>
                      </div>
                    </td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-tabpanel>
            </p-tabpanels>
          </p-tabs>
        } @else if (loadError()) {
          <p class="integration-diagnostics__error">{{ loadError() }}</p>
        } @else {
          <p>{{ 'common.loading' | translate }}</p>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './integration-diagnostics.page.scss',
})
export class IntegrationDiagnosticsPage {
  private readonly integrationService = inject(IntegrationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly diagnostics = signal<IntegrationDiagnostics | null>(null);
  protected readonly loadError = signal<string | null>(null);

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
