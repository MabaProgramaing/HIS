import { Pipe, PipeTransform } from '@angular/core';
import { composeStockCode } from './stock-code.util';

/**
 * `{{ row.warehouseCode | glStockCode: row.itemCode }}` -- see `composeStockCode` for why the
 * identifier is composed at all.
 *
 * Pure, unlike `LocalizedNamePipe`: this depends only on its two inputs, not on the active
 * language. A code is a code in both directions.
 */
@Pipe({ name: 'glStockCode', standalone: true })
export class StockCodePipe implements PipeTransform {
  transform(placeCode: string | null | undefined, itemCode: string | null | undefined): string {
    return composeStockCode(placeCode, itemCode);
  }
}
