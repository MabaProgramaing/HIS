import { EnvironmentProviders, ErrorHandler, makeEnvironmentProviders } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { GREENLAND_APP_CONFIG } from './config/api-config.token';
import type { GreenLandAppConfig } from './config/api-config.model';
import { authInterceptor } from './auth/auth.interceptor';
import { correlationIdInterceptor } from './http/correlation-id.interceptor';
import { errorInterceptor } from './http/error.interceptor';
import { GlobalErrorHandler } from './logging/error-logger.service';

/**
 * One-call setup for a module app's app.config.ts: registers the app's GreenLandAppConfig,
 * the HTTP interceptor chain (correlation id -> auth -> error normalization), and the global
 * error handler that feeds ErrorBoundaryComponent.
 */
export function provideGreenLandShared(config: GreenLandAppConfig): EnvironmentProviders {
  return makeEnvironmentProviders([
    { provide: GREENLAND_APP_CONFIG, useValue: config },
    { provide: ErrorHandler, useClass: GlobalErrorHandler },
    provideHttpClient(withInterceptors([correlationIdInterceptor, authInterceptor, errorInterceptor])),
  ]);
}
