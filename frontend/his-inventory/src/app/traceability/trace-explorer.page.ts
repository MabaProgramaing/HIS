import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { TraceChain, TraceNode, TraceNodeKind } from './traceability.models';
import { TraceabilityService } from './traceability.service';

type SearchBy = 'lotNumber' | 'stockLotId' | 'stockSerialId' | 'patientId';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const NODE_SEVERITY: Record<TraceNodeKind, TagSeverity> = {
  Supplier: 'secondary',
  PurchaseOrder: 'secondary',
  GoodsReceipt: 'info',
  QualityInspection: 'info',
  StockLot: 'success',
  Movement: 'info',
  Consumption: 'warn',
  SupplierReturn: 'danger',
};

@Component({
  selector: 'his-inventory-trace-explorer-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ReactiveFormsModule,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    NgTemplateOutlet,
    ButtonModule,
    CardModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="trace-explorer">
        <header class="trace-explorer__header">
          <div>
            <h1>{{ 'nav.traceExplorer' | translate }}</h1>
            <p class="trace-explorer__subtitle">{{ 'trace.subtitle' | translate }}</p>
          </div>
        </header>

        <p-card>
          <form [formGroup]="searchForm" (ngSubmit)="search()" class="trace-explorer__search-form">
            <label class="trace-explorer__field" for="trace-search-by">
              {{ 'trace.searchBy' | translate }}
              <p-select
                inputId="trace-search-by"
                formControlName="searchBy"
                [options]="searchByOptions()"
                optionLabel="label"
                optionValue="value"
              />
            </label>

            <label class="trace-explorer__field trace-explorer__field--grow" for="trace-value">
              {{ 'trace.value' | translate }}
              <input id="trace-value" pInputText formControlName="value" [placeholder]="'trace.valuePlaceholder' | translate" />
            </label>

            <p-button
              type="submit"
              [loading]="loading()"
              [disabled]="searchForm.invalid"
              [label]="'trace.trace' | translate"
            />
          </form>
        </p-card>

        @if (chain(); as chain) {
          @if (chain.isRecallBlocked) {
            <p-message severity="error" [closable]="false">
              {{ 'trace.recallBlockedNotice' | translate }}
            </p-message>
          }

          <p-card [header]="'trace.batchHeader' | translate">
            <dl class="trace-explorer__meta">
              <dt>{{ 'expiringStock.lotNumber' | translate }}</dt>
              <dd>{{ chain.lotNumber || '—' }}</dd>

              <dt>{{ 'common.item' | translate }}</dt>
              <dd>{{ chain.itemCode }} — {{ chain.itemName }}</dd>

              <dt>{{ 'expiringStock.expiryDate' | translate }}</dt>
              <dd>{{ chain.expiryDate || '—' }}</dd>

              <dt>{{ 'trace.affectedPatients' | translate }}</dt>
              <dd>
                @if (chain.affectedPatientCount > 0) {
                  <p-tag severity="warn" [value]="chain.affectedPatientCount.toString()" />
                } @else {
                  0
                }
              </dd>
            </dl>
          </p-card>

          <p-card [header]="'trace.backwardHeader' | translate">
            <p class="trace-explorer__direction-hint">{{ 'trace.backwardHint' | translate }}</p>
            <ng-container [ngTemplateOutlet]="timeline" [ngTemplateOutletContext]="{ $implicit: chain.backward }" />
          </p-card>

          <p-card [header]="'trace.forwardHeader' | translate">
            <p class="trace-explorer__direction-hint">{{ 'trace.forwardHint' | translate }}</p>
            <ng-container [ngTemplateOutlet]="timeline" [ngTemplateOutletContext]="{ $implicit: chain.forward }" />
          </p-card>
        }
      </div>

      <ng-template #timeline let-nodes>
        <p-table [value]="nodes" styleClass="inventory-table">
          <ng-template #header>
            <tr>
              <th>{{ 'trace.step' | translate }}</th>
              <th>{{ 'trace.what' | translate }}</th>
              <th>{{ 'warehouseTransfers.detail.reference' | translate }}</th>
              <th>{{ 'common.quantity' | translate }}</th>
              <th>{{ 'trace.detail' | translate }}</th>
              <th>{{ 'trace.when' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-node>
            <tr>
              <td>
                <p-tag [severity]="nodeSeverity(node)" [value]="'trace.nodeKind.' + node.kind | translate" />
              </td>
              <td>{{ node.label }}</td>
              <td>{{ node.reference || '—' }}</td>
              <td>{{ node.quantity !== null ? (node.quantity | number: '1.0-4') : '—' }}</td>
              <td>{{ node.detail || '—' }}</td>
              <td>{{ node.occurredAt | date: 'short' }}</td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="6">
                <div class="inventory-empty">
                  <p class="inventory-empty__title">{{ 'trace.noSteps' | translate }}</p>
                </div>
              </td>
            </tr>
          </ng-template>
        </p-table>
      </ng-template>
    </gl-app-shell-layout>
  `,
  styleUrl: './trace-explorer.page.scss',
})
export class TraceExplorerPage {
  private readonly traceabilityService = inject(TraceabilityService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly chain = signal<TraceChain | null>(null);
  protected readonly loading = signal(false);

  protected readonly searchForm = this.formBuilder.nonNullable.group({
    // Lot number is the default because that is what a recall notice names.
    searchBy: ['lotNumber' as SearchBy, [Validators.required]],
    value: ['', [Validators.required]],
  });

  protected searchByOptions() {
    return (['lotNumber', 'stockLotId', 'stockSerialId', 'patientId'] as SearchBy[]).map((value) => ({
      value,
      label: this.translate.instant(`trace.searchByValue.${value}`),
    }));
  }

  protected nodeSeverity(node: TraceNode): TagSeverity {
    return NODE_SEVERITY[node.kind];
  }

  protected search(): void {
    if (this.searchForm.invalid) {
      return;
    }

    const { searchBy, value } = this.searchForm.getRawValue();
    this.loading.set(true);

    this.traceabilityService.trace({ [searchBy]: value.trim() }).subscribe({
      next: (chain) => {
        this.chain.set(chain);
        this.loading.set(false);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('trace.notFound'));
        this.chain.set(null);
        this.loading.set(false);
      },
    });
  }
}
