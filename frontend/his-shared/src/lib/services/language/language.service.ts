import { Injectable, inject } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { AppDirection, DirectionService } from '../direction/direction.service';

export type AppLanguage = 'en' | 'ar';

const STORAGE_KEY = 'gl-language';
const DIRECTION_BY_LANGUAGE: Record<AppLanguage, AppDirection> = {
  en: 'ltr',
  ar: 'rtl',
};

/**
 * App-shell-level UI language. Wraps `TranslateService.use()` so switching the language also
 * flips `DirectionService`'s direction to match -- a hospital user choosing Arabic virtually
 * always also wants RTL, so the two are kept as one coherent action rather than independent
 * toggles (which could otherwise produce a confusing English-but-RTL or Arabic-but-LTR state).
 *
 * Persists the chosen language to localStorage using the same mechanism/convention as
 * `DirectionService` (a dedicated `gl-*` key, best-effort write wrapped in try/catch).
 */
@Injectable({ providedIn: 'root' })
export class LanguageService {
  private readonly translate = inject(TranslateService);
  private readonly directionService = inject(DirectionService);

  /** Reactive current language, sourced directly from TranslateService's own signal. */
  readonly language = this.translate.currentLang;

  constructor() {
    const initial = readStoredLanguage();
    this.setLanguage(initial);
  }

  setLanguage(language: AppLanguage): void {
    this.translate.use(language);
    this.directionService.setDirection(DIRECTION_BY_LANGUAGE[language]);
    try {
      localStorage.setItem(STORAGE_KEY, language);
    } catch {
      // localStorage unavailable (e.g. private browsing) -- language still applies for this session.
    }
  }

  toggle(): void {
    const current = this.translate.getCurrentLang();
    this.setLanguage(current === 'ar' ? 'en' : 'ar');
  }
}

function readStoredLanguage(): AppLanguage {
  try {
    const stored = localStorage.getItem(STORAGE_KEY);
    return stored === 'ar' ? 'ar' : 'en';
  } catch {
    return 'en';
  }
}
