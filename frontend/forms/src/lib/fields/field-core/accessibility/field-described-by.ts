/** `aria-describedby` should point at the error element only while there is an error to announce. */
export function describedByErrorId(fieldId: string, hasError: boolean): string | undefined {
  return hasError ? `${fieldId}-error` : undefined;
}
