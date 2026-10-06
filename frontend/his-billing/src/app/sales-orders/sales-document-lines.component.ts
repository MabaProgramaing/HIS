import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { describeLineDiscount } from '../discounts/discount-labels';
import { SalesDocumentLine } from './sales-order.models';
import { SalesDocumentLookups } from './sales-document-lookups';

/** The priced lines of a quotation or order, with where each discount came from -- and, for an order, how far
 * each line has got (reserved, delivered, invoiced). */
@Component({
  selector: 'his-billing-sales-document-lines',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, TranslatePipe],
  template: `
    <table class="inv-page__lines">
      <thead>
        <tr>
          <th>#</th>
          <th>{{ 'salesOrders.lines.itemDescription' | translate }}</th>
          <th>{{ 'salesOrders.lines.qty' | translate }}</th>
          <th>{{ 'salesOrders.lines.unitPrice' | translate }}</th>
          <th>{{ 'salesOrders.lines.discount' | translate }}</th>
          <th>{{ 'salesOrders.lines.net' | translate }}</th>
          <th>{{ 'common.account' | translate }}</th>
          <th>{{ 'salesOrders.lines.tax' | translate }}</th>
          <th>{{ 'salesOrders.lines.lineTotal' | translate }}</th>
          @if (showProgress()) {
            <th>{{ 'salesOrders.doc.reserved' | translate }}</th>
            <th>{{ 'salesOrders.lines.delivered' | translate }}</th>
            <th>{{ 'salesOrders.lines.invoiced' | translate }}</th>
          }
        </tr>
      </thead>
      <tbody>
        @for (line of lines(); track line.id) {
          <tr>
            <td>{{ line.lineNumber }}</td>
            <td>{{ label(line) }}</td>
            <td>{{ line.quantity | number: '1.0-4' }}</td>
            <td>{{ line.unitPrice | number: '1.2-4' }}</td>
            <td>
              {{ line.discountAmount | number: '1.2-2' }}
              @if (line.discountAmount > 0) {
                <small class="inv-page__discount-source">{{ discountLabel(line) }}</small>
              }
            </td>
            <td>{{ line.netAmount | number: '1.2-2' }}</td>
            <td>{{ lookups().accountCode(line.revenueAccountId) }}</td>
            <td>{{ lookups().taxLabel(line.taxCodeId, line.taxGroupId) }} {{ line.taxAmount | number: '1.2-2' }}</td>
            <td>{{ line.lineTotal | number: '1.2-2' }}</td>
            @if (showProgress()) {
              <td>{{ line.itemId ? (line.reservedQuantity | number: '1.0-4') : '--' }}</td>
              <td>{{ line.itemId ? (line.deliveredQuantity | number: '1.0-4') : '--' }}</td>
              <td>{{ line.invoicedQuantity | number: '1.0-4' }}</td>
            }
          </tr>
        }
      </tbody>
    </table>
  `,
  styleUrl: '../sales-invoices/sales-invoice-list.page.scss',
})
export class SalesDocumentLinesComponent {
  readonly lines = input.required<SalesDocumentLine[]>();
  readonly lookups = input.required<SalesDocumentLookups>();
  readonly showProgress = input(false);

  private readonly translate = inject(TranslateService);

  protected readonly discountLabel = (line: SalesDocumentLine): string =>
    describeLineDiscount(line, (key) => this.translate.instant(key));

  protected label(line: SalesDocumentLine): string {
    const item = line.itemCode ? `${line.itemCode} -- ${line.itemName}` : '';
    return [item, line.description].filter(Boolean).join(': ');
  }
}
