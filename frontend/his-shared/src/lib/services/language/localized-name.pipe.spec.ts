import { TestBed } from '@angular/core/testing';
import { Observable, of } from 'rxjs';
import { provideTranslateService, TranslateLoader, TranslateService, TranslationObject } from '@ngx-translate/core';
import { LocalizedNamePipe } from './localized-name.pipe';

class FakeTranslateLoader implements TranslateLoader {
  getTranslation(): Observable<TranslationObject> {
    return of({});
  }
}

describe('LocalizedNamePipe', () => {
  let pipe: LocalizedNamePipe;
  let translate: TranslateService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideTranslateService({
          lang: 'en',
          fallbackLang: 'en',
          loader: { provide: TranslateLoader, useClass: FakeTranslateLoader },
        }),
        LocalizedNamePipe,
      ],
    });
    pipe = TestBed.inject(LocalizedNamePipe);
    translate = TestBed.inject(TranslateService);
  });

  it('returns the English name when language is en', () => {
    expect(pipe.transform({ name: 'Gloves', arabicName: 'قفازات' })).toBe('Gloves');
    expect(pipe.transform('Gloves', 'قفازات')).toBe('Gloves');
  });

  it('returns the Arabic name when language is ar', () => {
    translate.use('ar');
    expect(pipe.transform({ name: 'Gloves', arabicName: 'قفازات' })).toBe('قفازات');
    expect(pipe.transform('Gloves', 'قفازات')).toBe('قفازات');
  });

  it('falls back to the English name in ar when the Arabic name is missing', () => {
    translate.use('ar');
    expect(pipe.transform({ name: 'Gloves', arabicName: null })).toBe('Gloves');
    expect(pipe.transform('Gloves', undefined)).toBe('Gloves');
  });

  it('returns an empty string when nothing is provided', () => {
    expect(pipe.transform(null)).toBe('');
    expect(pipe.transform(undefined, undefined)).toBe('');
  });
});
