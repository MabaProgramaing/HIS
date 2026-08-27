import { Pipe, PipeTransform, inject } from '@angular/core';
import { LanguageService } from './language.service';

/**
 * Picks the Arabic name when the UI language is Arabic, otherwise the default (English) name --
 * with a silent fallback to the default name whenever the Arabic one is missing, so screens never
 * show a blank label while Arabic names are still being backfilled.
 *
 * Accepts either a `{ name, arabicName }`-shaped object or the two strings directly, so it works
 * both for master-data rows and for the denormalized `*ArabicName` fields the transactional list
 * DTOs now carry (e.g. `supplierName` / `supplierArabicName`).
 *
 * Not marked pure: it depends on the active language, which changes at runtime without the input
 * object identity changing. It reads `LanguageService.language` (a signal) so Angular re-evaluates
 * it whenever the language toggles.
 */
@Pipe({ name: 'localizedName', standalone: true, pure: false })
export class LocalizedNamePipe implements PipeTransform {
  private readonly languageService = inject(LanguageService);

  transform(value: { name?: string | null; arabicName?: string | null } | string | null | undefined): string;
  transform(name: string | null | undefined, arabicName: string | null | undefined): string;
  transform(
    valueOrName: { name?: string | null; arabicName?: string | null } | string | null | undefined,
    arabicName?: string | null,
  ): string {
    const isArabic = this.languageService.language() === 'ar';

    if (valueOrName !== null && typeof valueOrName === 'object') {
      const preferred = isArabic ? valueOrName.arabicName : valueOrName.name;
      return (preferred || valueOrName.name || valueOrName.arabicName || '').toString();
    }

    const englishName = valueOrName ?? '';
    const preferred = isArabic ? arabicName : englishName;
    return (preferred || englishName || arabicName || '').toString();
  }
}
