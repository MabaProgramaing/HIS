import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  DataTableCellDirective,
  DataTableComponent,
  DataTableFiltersDirective,
  LocalizedNamePipe,
  ToastService,
  localDateKey,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { SupplierScorecard, SupplierScorecardReport } from './scorecard.models';
import { ScorecardService } from './scorecard.service';

type TagSeverity = 'success' | 'info' | 'warn' | 'danger' | 'secondary';

const GRADE_SEVERITY: Record<string, TagSeverity> = {
  A: 'success',
  B: 'success',
  C: 'warn',
  D: 'danger',
  E: 'danger',
};

@Component({
  selector: 'his-inventory-scorecard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    DecimalPipe,
    ButtonModule,
    InputTextModule,
    MessageModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.supplierScorecards' | translate"
      [subtitle]="'scorecards.subtitle' | translate"
    >
        <p-message severity="info" [closable]="false">
          {{ 'scorecards.methodHint' | translate }}
        </p-message>

        @if (report(); as data) {
          @if (data.suppliersUnrated > 0) {
            <p-message severity="warn" [closable]="false">
              {{ 'scorecards.unratedNote' | translate: { count: data.suppliersUnrated } }}
            </p-message>
          }

          <gl-data-table
            [items]="data.scorecards"
            [columns]="columns()"
            [loading]="loading()"
            [lazy]="false"
            [rowKey]="'supplierId'"
            [showFiltersButton]="true"
          >
            <ng-template glFilters>
              <form [formGroup]="filterForm" (ngSubmit)="load()" class="scorecards__filters">
                <label class="inventory-field" for="sc-from">
                  {{ 'consignment.effectiveFrom' | translate }}
                  <input id="sc-from" pInputText type="date" formControlName="periodStart" />
                </label>

                <label class="inventory-field" for="sc-to">
                  {{ 'consignment.effectiveTo' | translate }}
                  <input id="sc-to" pInputText type="date" formControlName="periodEnd" />
                </label>

                <p-button type="submit" [loading]="loading()" [label]="'scorecards.run' | translate" />
              </form>
            </ng-template>
            <ng-template glCell="supplier" let-row>
              {{ row.supplierCode }} — {{ row.supplierName | localizedName: row.supplierArabicName }}
            </ng-template>
            <ng-template glCell="score" let-row>
              @if (row.overallScore !== null) {
                <p-tag [severity]="gradeSeverity(row.grade)" [value]="row.grade ?? ''" />
                <span class="scorecards__score">{{ row.overallScore | number: '1.0-1' }}</span>
              } @else {
                <span class="scorecards__unrated">{{ 'scorecards.unrated' | translate }}</span>
              }
            </ng-template>
            <ng-template glCell="onTime" let-row>
              {{ percent(row.onTimeDeliveryPercent) }}
              @if (row.averageDelayDays !== null) {
                <span class="scorecards__detail">
                  {{ 'scorecards.avgDelay' | translate: { days: (row.averageDelayDays | number: '1.0-1') } }}
                </span>
              }
            </ng-template>
            <ng-template glCell="quality" let-row>
              {{ percent(row.qualityAcceptancePercent) }}
              @if (row.quantityRejected > 0) {
                <span class="scorecards__detail">
                  {{ 'scorecards.rejected' | translate: { qty: (row.quantityRejected | number: '1.0-2') } }}
                </span>
              }
            </ng-template>
            <ng-template glCell="problems" let-row>
              @if (row.coldChainFailures > 0) {
                <p-tag
                  severity="danger"
                  [value]="'scorecards.coldChain' | translate: { count: row.coldChainFailures }"
                />
              }
              @if (row.receiptsWithDiscrepancies > 0) {
                <p-tag
                  severity="warn"
                  [value]="'scorecards.discrepancies' | translate: { count: row.receiptsWithDiscrepancies }"
                />
              }
              @if (row.openSupplierReturns > 0) {
                <p-tag
                  severity="warn"
                  [value]="'scorecards.openReturns' | translate: { count: row.openSupplierReturns }"
                />
              }
            </ng-template>
          </gl-data-table>
        }
      </his-inventory-page>
  `,
  styleUrl: './scorecard.page.scss',
})
export class ScorecardPage {
  private readonly scorecardService = inject(ScorecardService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly report = signal<SupplierScorecardReport | null>(null);
  protected readonly loading = signal(false);

  protected readonly columns = computed<DataTableColumn<SupplierScorecard>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'supplier', header: this.translate.instant('common.supplier'), alwaysVisible: true, exportable: false },
      { key: 'score', header: this.translate.instant('scorecards.score'), exportable: false },
      { key: 'onTime', header: this.translate.instant('scorecards.onTime'), exportable: false },
      { key: 'quality', header: this.translate.instant('scorecards.quality'), exportable: false },
      { key: 'fillRate', header: this.translate.instant('scorecards.fillRate'), cell: (row) => this.percent(row.fillRatePercent) },
      { key: 'orders', header: this.translate.instant('scorecards.orders'), cell: (row) => `${row.ordersReceived} / ${row.ordersPlaced}` },
      { key: 'problems', header: this.translate.instant('scorecards.problems'), exportable: false },
    ];
  });

  protected readonly filterForm = this.formBuilder.nonNullable.group({
    periodStart: [this.oneYearAgo(), [Validators.required]],
    periodEnd: [localDateKey(), [Validators.required]],
  });

  constructor() {
    this.load();
  }

  protected gradeSeverity(grade: string | null): TagSeverity {
    return grade ? (GRADE_SEVERITY[grade] ?? 'secondary') : 'secondary';
  }

  /** An unmeasured ratio reads as a dash, never as zero. */
  protected percent(value: number | null): string {
    return value === null ? '—' : `${value.toFixed(1)}%`;
  }

  protected load(): void {
    if (this.filterForm.invalid) {
      return;
    }

    const value = this.filterForm.getRawValue();
    this.loading.set(true);

    this.scorecardService.get({ periodStart: value.periodStart, periodEnd: value.periodEnd }).subscribe({
      next: (data) => {
        this.report.set(data);
        this.loading.set(false);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('scorecards.loadError'));
        this.loading.set(false);
      },
    });
  }

  private oneYearAgo(): string {
    const date = new Date();
    date.setFullYear(date.getFullYear() - 1);
    return localDateKey(date);
  }
}
