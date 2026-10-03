/**
 * The transaction currencies offered on inventory forms -- the same four the backend seeds into
 * Billing (shekel base, dinar, dollar, euro). The value is the ISO 4217 code the API stores.
 */
export const DEFAULT_CURRENCY = 'ILS';

export const CURRENCY_OPTIONS: { value: string; label: string }[] = [
  { value: 'ILS', label: 'ILS ₪' },
  { value: 'JOD', label: 'JOD' },
  { value: 'USD', label: 'USD $' },
  { value: 'EUR', label: 'EUR €' },
];
