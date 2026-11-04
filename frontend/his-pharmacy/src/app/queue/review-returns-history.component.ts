import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { DataTableComponent, type DataTableColumn } from '@greenland/his-shared';
import { PharmacyReturn } from './queue.models';

/**
 * What came back, how much of it, and what was done with it.
 *
 * Read-only, lifted out of `order-review.page.ts`. The disposition column is the set of
 * dispositions across the return's lines rather than one per line, because a return of three items
 * sent two ways is one decision a pharmacist wants to read at a glance, not three rows.
 */
@Component({
  selector: 'his-pharmacy-review-returns-history',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DataTableComponent, TranslatePipe],
  template: `
    <section class="review__section">
      <h2>{{ 'returns.historyTitle' | translate }}</h2>
      <gl-data-table [items]="returns()" [columns]="columns()" [lazy]="false" [rowKey]="'id'" />
    </section>
  `,
  styleUrl: './order-review.page.scss',
})
export class ReviewReturnsHistoryComponent {
  private readonly translate = inject(TranslateService);

  readonly returns = input.required<PharmacyReturn[]>();

  protected readonly columns = computed<DataTableColumn<PharmacyReturn>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('returns.number'), alwaysVisible: true, cell: (row) => row.number },
      { key: 'quantity', header: this.translate.instant('review.quantity'), cell: (row) => String(this.returnTotal(row)) },
      { key: 'disposition', header: this.translate.instant('returns.disposition'), cell: (row) => this.dispositionSummary(row) },
      { key: 'witness', header: this.translate.instant('returns.witness'), cell: (row) => row.witnessName || '—' },
      { key: 'receivedBy', header: this.translate.instant('returns.receivedBy'), cell: (row) => row.receivedByName },
    ];
  });

  protected returnTotal(pharmacyReturn: PharmacyReturn): number {
    return pharmacyReturn.lines.reduce((sum, line) => sum + line.quantity, 0);
  }

  protected dispositionSummary(pharmacyReturn: PharmacyReturn): string {
    return [...new Set(pharmacyReturn.lines.map((line) => line.disposition))]
      .map((disposition) => this.translate.instant(`returns.dispositions.${disposition}`))
      .join(', ');
  }
}
