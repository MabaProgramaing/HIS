import { TranslateService } from '@ngx-translate/core';

/**
 * Shared chrome is rendered inside every module app, and not every app's catalog carries every
 * "common.*" key yet. So a missing key shows the given fallback in the current language instead of
 * the raw key. Reading currentLang() keeps a computed() that calls this reactive to language changes.
 */
export function translateOrFallback(
  translate: TranslateService,
  key: string,
  fallback: { en: string; ar: string },
): string {
  const language = translate.currentLang();
  const translated = translate.instant(key);
  return translated === key ? (language === 'ar' ? fallback.ar : fallback.en) : translated;
}
