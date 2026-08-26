import { TestBed } from '@angular/core/testing';
import { Observable, of } from 'rxjs';
import { provideTranslateService, TranslateLoader, TranslateService, TranslationObject } from '@ngx-translate/core';
import { LanguageService } from './language.service';
import { DirectionService } from '../direction/direction.service';

const STORAGE_KEY = 'gl-language';
const DIRECTION_STORAGE_KEY = 'gl-direction';

/**
 * Deterministic stand-in for the real HTTP-backed loader (TranslateHttpLoader) -- returns fixed
 * in-memory catalogs synchronously so tests don't depend on a network fetch of /i18n/*.json.
 */
class FakeTranslateLoader implements TranslateLoader {
  private readonly catalogs: Record<string, TranslationObject> = {
    en: { greeting: { hello: 'Hello' } },
    ar: { greeting: { hello: 'Hello (ar stub)' } },
  };

  getTranslation(lang: string): Observable<TranslationObject> {
    return of(this.catalogs[lang] ?? {});
  }
}

describe('LanguageService', () => {
  beforeEach(() => {
    localStorage.removeItem(STORAGE_KEY);
    localStorage.removeItem(DIRECTION_STORAGE_KEY);
    document.documentElement.removeAttribute('dir');
    document.documentElement.removeAttribute('lang');

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService({
          lang: 'en',
          fallbackLang: 'en',
          loader: { provide: TranslateLoader, useClass: FakeTranslateLoader },
        }),
      ],
    });
  });

  it('resolves a known key to its English value with en active', () => {
    const translate = TestBed.inject(TranslateService);

    expect(translate.instant('greeting.hello')).toBe('Hello');
  });

  it('resolves the key to the ar catalog value after switching to ar', () => {
    const translate = TestBed.inject(TranslateService);

    translate.use('ar');

    expect(translate.instant('greeting.hello')).toBe('Hello (ar stub)');
  });

  it('setLanguage switches TranslateService language and flips DirectionService to rtl', () => {
    const service = TestBed.inject(LanguageService);
    const translate = TestBed.inject(TranslateService);
    const directionService = TestBed.inject(DirectionService);
    TestBed.flushEffects();

    service.setLanguage('ar');

    expect(translate.getCurrentLang()).toBe('ar');
    expect(directionService.direction()).toBe('rtl');
    expect(translate.instant('greeting.hello')).toBe('Hello (ar stub)');
  });

  it('setLanguage back to en flips DirectionService to ltr', () => {
    const service = TestBed.inject(LanguageService);
    const directionService = TestBed.inject(DirectionService);
    TestBed.flushEffects();

    service.setLanguage('ar');
    service.setLanguage('en');

    expect(directionService.direction()).toBe('ltr');
  });

  it('toggle flips between en and ar', () => {
    const service = TestBed.inject(LanguageService);
    const translate = TestBed.inject(TranslateService);

    const initialLang = translate.getCurrentLang();
    service.toggle();
    const toggledLang = translate.getCurrentLang();

    expect(toggledLang).not.toBe(initialLang);
  });

  it('persists the chosen language to localStorage under the gl-language key', () => {
    const service = TestBed.inject(LanguageService);

    service.setLanguage('ar');

    expect(localStorage.getItem(STORAGE_KEY)).toBe('ar');
  });
});
