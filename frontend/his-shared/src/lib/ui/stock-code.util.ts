/**
 * The identifier a storekeeper reads off a stock list: where it is, then what it is.
 *
 * A stock row is not a catalogue entry. The same item held in two warehouses is two different
 * things to someone sent to fetch one of them, and an item code alone does not say which. Composing
 * the place into the identifier answers "where do I walk" without the reader having to pair up two
 * columns by eye.
 *
 * Presentation only, deliberately. No DTO carries this string: the separator and the order are a
 * display decision, and baking them into the eight API contracts that would need them freezes both
 * forever. Nothing may parse the result either -- item codes already contain hyphens, so
 * `MAIN-ITEM-0012` cannot be split back into its parts, and anything needing the pieces should take
 * the two fields it was given.
 */
export function composeStockCode(placeCode: string | null | undefined, itemCode: string | null | undefined): string {
  const place = placeCode?.trim();
  const item = itemCode?.trim() ?? '';

  // No place is a real state, not an error: an item with stock in no warehouse yet, and the
  // turnover and slow-moving reports which aggregate across warehouses on purpose. Rendering a
  // leading separator there would read as a missing value rather than an absent one.
  return place ? `${place}-${item}` : item;
}
