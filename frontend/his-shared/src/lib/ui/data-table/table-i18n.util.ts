import type { TranslateService } from '@ngx-translate/core';

/**
 * `translate.instant(key)` with a safe fallback -- `gl-data-table` and its toolbar pieces are
 * shared across apps with independent i18n catalogs, so a key defined here may not exist yet in
 * the host app's JSON. Returns the fallback instead of the raw key in that case. Call from inside
 * a `computed()` that also reads `translate.currentLang()` so it recomputes on language change.
 */
export function translateFallback(translate: TranslateService, key: string, fallback: string): string {
  const translated = translate.instant(key);
  return translated === key ? fallback : translated;
}
