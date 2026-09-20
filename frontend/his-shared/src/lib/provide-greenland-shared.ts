import { EnvironmentProviders, ErrorHandler, makeEnvironmentProviders } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideAnimationsAsync } from '@angular/platform-browser/animations/async';
import { providePrimeNG } from 'primeng/config';
import { ConfirmationService, MessageService } from 'primeng/api';
import { provideTranslateService } from '@ngx-translate/core';
import { provideTranslateHttpLoader } from '@ngx-translate/http-loader';
import { GREENLAND_APP_CONFIG } from './config/api-config.token';
import type { GreenLandAppConfig } from './config/api-config.model';
import { authInterceptor } from './auth/auth.interceptor';
import { facilityContextInterceptor } from './services/facility-context/facility-context.interceptor';
import { languageInterceptor } from './http/language.interceptor';
import { correlationIdInterceptor } from './http/correlation-id.interceptor';
import { errorInterceptor } from './http/error.interceptor';
import { GlobalErrorHandler } from './logging/error-logger.service';
import { GreenLandPreset } from './theme/greenland-preset';

/**
 * One-call setup for a module app's app.config.ts: registers the app's GreenLandAppConfig,
 * the HTTP interceptor chain (correlation id -> auth -> error normalization), the global
 * error handler that feeds ErrorBoundaryComponent, and PrimeNG (theme + the services its
 * ConfirmDialogService/ToastService wrappers delegate to).
 */
export function provideGreenLandShared(config: GreenLandAppConfig): EnvironmentProviders {
  return makeEnvironmentProviders([
    { provide: GREENLAND_APP_CONFIG, useValue: config },
    { provide: ErrorHandler, useClass: GlobalErrorHandler },
    provideHttpClient(withInterceptors([correlationIdInterceptor, authInterceptor, facilityContextInterceptor, languageInterceptor, errorInterceptor])),
    // provideAnimationsAsync is deprecated (removal intended for Angular v23) but still the only
    // way to give PrimeNG's overlay/dialog/toast transitions a working Angular Animations root
    // injector on v22 -- PrimeNG hasn't moved off @angular/animations internally yet.
    provideAnimationsAsync(),
    providePrimeNG({
      theme: {
        preset: GreenLandPreset,
        options: { darkModeSelector: '[data-theme="dark"]' },
      },
      ripple: true,
      license: config.primeNgLicenseKey,
    }),
    MessageService,
    ConfirmationService,
    // Runtime-switchable translation (not @angular/localize's build-time i18n) so one build can
    // serve both languages, switched live -- matching how DirectionService's LTR/RTL toggle
    // already works. `useHttpBackend: true` fetches the JSON catalogs via a plain HttpBackend
    // client, bypassing the auth/correlation-id/error interceptor chain above -- these are
    // static assets, not API calls, and shouldn't carry an Authorization header or get
    // reinterpreted by the API error normalizer.
    // The prefix is deliberately relative (no leading slash): each module app is deployed under
    // its own baseHref (e.g. /inventory/, /hr/), and every app shares this same provider function,
    // so a hardcoded absolute "/i18n/" 404s for every app except one served at the domain root --
    // it resolved to the wrong path in production, causing the translate pipe to silently fall
    // back to rendering raw translation keys instead of resolved text.
    provideTranslateService({
      lang: 'en',
      fallbackLang: 'en',
      loader: provideTranslateHttpLoader({
        prefix: 'i18n/',
        suffix: '.json',
        useHttpBackend: true,
      }),
    }),
  ]);
}
