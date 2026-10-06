import { InvoiceLineDiscount } from './discount.models';

/**
 * "line 10.00 manual · item 5.00 SPRING · invoice 3.33 VOL10" -- each stage that took something, and from where.
 * Pass `translate` (e.g. `TranslateService.instant`) to label the stages from `discounts.lineSource.*`; without it
 * the English words are used.
 */
export function describeLineDiscount(line: { discount: InvoiceLineDiscount }, translate?: (key: string) => string): string {
  const d = line.discount;
  const label = (word: string): string => (translate ? translate(`discounts.lineSource.${word}`) : word);
  const stages: [string, number, string | null][] = [
    ['line', d.lineDiscountAmount, d.lineDiscountSource],
    ['item', d.itemDiscountAmount, d.itemDiscountSource],
    ['invoice', d.invoiceDiscountAmount, d.invoiceDiscountSource],
  ];

  return stages
    .filter(([, amount]) => amount > 0)
    .map(([stage, amount, source]) => `${label(stage)} ${amount.toFixed(2)} ${source ?? label('manual')}`)
    .join(' · ');
}
