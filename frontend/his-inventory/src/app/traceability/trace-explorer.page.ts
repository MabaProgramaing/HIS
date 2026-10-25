import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { DataTableCellDirective, DataTableComponent, ToastService, type DataTableColumn } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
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
    ReactiveFormsModule,
    InventoryPageComponent,
    DataTableCellDirective,
    DataTableComponent,
    DatePipe,
    DecimalPipe,
    NgTemplateOutlet,
    ButtonModule,
    CardModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.traceExplorer' | translate"
      [subtitle]="'trace.subtitle' | translate"
    >

        <p-card>
          <form [formGroup]="searchForm" (ngSubmit)="search()" class="trace-explorer__search-form">
            <label class="inventory-field" for="trace-search-by">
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
      </his-inventory-page>

      <ng-template #timeline let-nodes>
        <gl-data-table [items]="nodes" [columns]="nodeColumns()" [lazy]="false" [rowKey]="'entityId'">
          <ng-template glCell="step" let-node>
            <p-tag [severity]="nodeSeverity(node)" [value]="'trace.nodeKind.' + node.kind | translate" />
          </ng-template>
          <ng-template glCell="quantity" let-node>
            {{ node.quantity !== null ? (node.quantity | number: '1.0-4') : '—' }}
          </ng-template>
          <ng-template glCell="when" let-node>
            {{ node.occurredAt | date: 'short' }}
          </ng-template>
        </gl-data-table>
      </ng-template>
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

  protected readonly nodeColumns = computed<DataTableColumn<TraceNode>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'step', header: this.translate.instant('trace.step'), alwaysVisible: true, exportable: false },
      { key: 'what', header: this.translate.instant('trace.what'), cell: (row) => row.label },
      { key: 'reference', header: this.translate.instant('warehouseTransfers.detail.reference'), cell: (row) => row.reference || '—' },
      { key: 'quantity', header: this.translate.instant('common.quantity'), exportable: false },
      { key: 'detail', header: this.translate.instant('trace.detail'), cell: (row) => row.detail || '—' },
      { key: 'when', header: this.translate.instant('trace.when'), exportable: false },
    ];
  });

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
