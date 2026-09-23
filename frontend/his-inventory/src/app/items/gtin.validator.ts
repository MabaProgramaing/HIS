import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/**
 * The GS1 modulo-10 check digit, mirroring the backend `Gs1CheckDigit`.
 *
 * Duplicated deliberately rather than round-tripped. The check digit exists to catch a keying error
 * the moment it is made; telling someone their GTIN was wrong after they saved and the server
 * answered is most of the value gone, and it is twelve lines of arithmetic.
 *
 * Weights alternate 3 and 1 from the *right*. Weighting from the left gives the right answer for
 * even-length keys and the wrong one for odd-length ones, which passes every GTIN-14 example and
 * fails on the EAN-13 printed on the box.
 */
export function gs1CheckDigit(body: string): number {
  let sum = 0;
  let weight = 3;

  for (let i = body.length - 1; i >= 0; i--) {
    sum += Number(body[i]) * weight;
    weight = weight === 3 ? 1 : 3;
  }

  return (10 - (sum % 10)) % 10;
}

/** Whether a complete GTIN — body plus trailing check digit — is self-consistent. */
export function isValidGtin(value: string | null | undefined): boolean {
  if (!value) {
    return false;
  }

  const trimmed = value.trim();

  // 18 digits is an SSCC, which is a pallet, not a product.
  if (![8, 12, 13, 14].includes(trimmed.length) || !/^\d+$/.test(trimmed)) {
    return false;
  }

  return gs1CheckDigit(trimmed.slice(0, -1)) === Number(trimmed.slice(-1));
}

/** Puts a GTIN into the 14-digit form the backend stores, or null if it is not a valid GTIN. */
export function normaliseGtin(value: string | null | undefined): string | null {
  return isValidGtin(value) ? (value as string).trim().padStart(14, '0') : null;
}

/** Empty is allowed — a GTIN is optional. A non-empty value has to be a real one. */
export function gtinValidator(): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const value = control.value as string | null;

    if (!value || !value.trim()) {
      return null;
    }

    return isValidGtin(value) ? null : { gtin: true };
  };
}
