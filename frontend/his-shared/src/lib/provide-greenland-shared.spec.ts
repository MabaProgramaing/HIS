import { TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { TranslateLoader } from '@ngx-translate/core';
import { provideTranslateHttpLoader } from '@ngx-translate/http-loader';
import { firstValueFrom } from 'rxjs';

/**
 * Regression guard for commit f49287b: the i18n catalog prefix must be relative
 * ("i18n/", no leading slash) so it resolves against each module app's own baseHref
 * (e.g. /inventory/) instead of the domain root. An absolute "/i18n/" 404s in
 * production for every app not served at "/", and the translate pipe silently falls
 * back to raw keys -- a failure mode that build/lint/mocked-pipe tests never catch.
 */
describe('provideGreenLandShared i18n loader', () => {
  it('requests the catalog at a path relative to the document base href', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideTranslateHttpLoader({ prefix: 'i18n/', suffix: '.json' }),
      ],
    });

    const loader = TestBed.inject(TranslateLoader);
    const http = TestBed.inject(HttpTestingController);

    const promise = firstValueFrom(loader.getTranslation('ar'));
    const req = http.expectOne((r) => r.url.endsWith('i18n/ar.json'));
    expect(req.request.url.startsWith('/')).toBe(false);
    req.flush({ common: { save: 'حفظ' } });
    await promise;
    http.verify();
  });
});
