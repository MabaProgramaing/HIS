import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, LocalizedNamePipe, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { SupplierScorecardReport } from './scorecard.models';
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
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    InventoryNavComponent,
    DecimalPipe,
    ButtonModule,
    InputTextModule,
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

      <div class="scorecards">
        <header class="scorecards__header">
          <div>
            <h1>{{ 'nav.supplierScorecards' | translate }}</h1>
            <p class="scorecards__subtitle">{{ 'scorecards.subtitle' | translate }}</p>
          </div>
        </header>

        <form [formGroup]="filterForm" (ngSubmit)="load()" class="scorecards__filters">
          <label class="scorecards__field" for="sc-from">
            {{ 'consignment.effectiveFrom' | translate }}
            <input id="sc-from" pInputText type="date" formControlName="periodStart" />
          </label>

          <label class="scorecards__field" for="sc-to">
            {{ 'consignment.effectiveTo' | translate }}
            <input id="sc-to" pInputText type="date" formControlName="periodEnd" />
          </label>

          <p-button type="submit" [loading]="loading()" [label]="'scorecards.run' | translate" />
        </form>

        <p-message severity="info" [closable]="false">
          {{ 'scorecards.methodHint' | translate }}
        </p-message>

        @if (report(); as data) {
          @if (data.suppliersUnrated > 0) {
            <p-message severity="warn" [closable]="false">
              {{ 'scorecards.unratedNote' | translate: { count: data.suppliersUnrated } }}
            </p-message>
          }

          <div class="scorecards__card">
            <p-table [value]="data.scorecards" [loading]="loading()" dataKey="supplierId" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.supplier' | translate }}</th>
                  <th>{{ 'scorecards.score' | translate }}</th>
                  <th>{{ 'scorecards.onTime' | translate }}</th>
                  <th>{{ 'scorecards.quality' | translate }}</th>
                  <th>{{ 'scorecards.fillRate' | translate }}</th>
                  <th>{{ 'scorecards.orders' | translate }}</th>
                  <th>{{ 'scorecards.problems' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr>
                  <td>{{ row.supplierCode }} — {{ row.supplierName | localizedName: row.supplierArabicName }}</td>
                  <td>
                    @if (row.overallScore !== null) {
                      <p-tag [severity]="gradeSeverity(row.grade)" [value]="row.grade ?? ''" />
                      <span class="scorecards__score">{{ row.overallScore | number: '1.0-1' }}</span>
                    } @else {
                      <span class="scorecards__unrated">{{ 'scorecards.unrated' | translate }}</span>
                    }
                  </td>
                  <td>
                    {{ percent(row.onTimeDeliveryPercent) }}
                    @if (row.averageDelayDays !== null) {
                      <span class="scorecards__detail">
                        {{ 'scorecards.avgDelay' | translate: { days: (row.averageDelayDays | number: '1.0-1') } }}
                      </span>
                    }
                  </td>
                  <td>
                    {{ percent(row.qualityAcceptancePercent) }}
                    @if (row.quantityRejected > 0) {
                      <span class="scorecards__detail">
                        {{ 'scorecards.rejected' | translate: { qty: (row.quantityRejected | number: '1.0-2') } }}
                      </span>
                    }
                  </td>
                  <td>{{ percent(row.fillRatePercent) }}</td>
                  <td>
                    {{ row.ordersReceived }} / {{ row.ordersPlaced }}
                  </td>
                  <td class="scorecards__problems">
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
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="7">
                    <div class="inventory-empty">
                      <span class="inventory-empty__icon"><i class="pi pi-star" aria-hidden="true"></i></span>
                      <p class="inventory-empty__title">{{ 'scorecards.emptyTitle' | translate }}</p>
                      <p class="inventory-empty__subtitle">{{ 'scorecards.emptySubtitle' | translate }}</p>
                    </div>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </div>
        }
      </div>
    </gl-app-shell-layout>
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

  protected readonly filterForm = this.formBuilder.nonNullable.group({
    periodStart: [this.oneYearAgo(), [Validators.required]],
    periodEnd: [new Date().toISOString().slice(0, 10), [Validators.required]],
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
    return date.toISOString().slice(0, 10);
  }
}
