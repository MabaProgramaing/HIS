import { InvoiceLineDiscount } from './discount.models';

/** "line 10.00 manual · item 5.00 SPRING · invoice 3.33 VOL10" -- each stage that took something, and from where. */
export function describeLineDiscount(line: { discount: InvoiceLineDiscount }): string {
  const d = line.discount;
  const stages: [string, number, string | null][] = [
    ['line', d.lineDiscountAmount, d.lineDiscountSource],
    ['item', d.itemDiscountAmount, d.itemDiscountSource],
    ['invoice', d.invoiceDiscountAmount, d.invoiceDiscountSource],
  ];

  return stages
    .filter(([, amount]) => amount > 0)
    .map(([stage, amount, source]) => `${stage} ${amount.toFixed(2)} ${source ?? 'manual'}`)
    .join(' · ');
}
