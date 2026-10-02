import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TableModule } from 'primeng/table';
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
  imports: [TableModule, TranslatePipe],
  template: `
    <section class="review__section">
      <h2>{{ 'returns.historyTitle' | translate }}</h2>
      <p-table [value]="returns()" dataKey="id" styleClass="pharmacy-table">
        <ng-template #header>
          <tr>
            <th>{{ 'returns.number' | translate }}</th>
            <th>{{ 'review.quantity' | translate }}</th>
            <th>{{ 'returns.disposition' | translate }}</th>
            <th>{{ 'returns.witness' | translate }}</th>
            <th>{{ 'returns.receivedBy' | translate }}</th>
          </tr>
        </ng-template>
        <ng-template #body let-pharmacyReturn>
          <tr>
            <td>{{ pharmacyReturn.number }}</td>
            <td>{{ returnTotal(pharmacyReturn) }}</td>
            <td>{{ dispositionSummary(pharmacyReturn) }}</td>
            <td>{{ pharmacyReturn.witnessName || '—' }}</td>
            <td>{{ pharmacyReturn.receivedByName }}</td>
          </tr>
        </ng-template>
      </p-table>
    </section>
  `,
  styleUrl: './order-review.page.scss',
})
export class ReviewReturnsHistoryComponent {
  private readonly translate = inject(TranslateService);

  readonly returns = input.required<PharmacyReturn[]>();

  protected returnTotal(pharmacyReturn: PharmacyReturn): number {
    return pharmacyReturn.lines.reduce((sum, line) => sum + line.quantity, 0);
  }

  protected dispositionSummary(pharmacyReturn: PharmacyReturn): string {
    return [...new Set(pharmacyReturn.lines.map((line) => line.disposition))]
      .map((disposition) => this.translate.instant(`returns.dispositions.${disposition}`))
      .join(', ');
  }
}
