import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideCommandPalette, provideGreenLandShared } from '@greenland/his-shared';
import { appRoutes } from './app.routes';
import { environment } from '../environments/environment';
import { PHARMACY_PALETTE } from './shared/pharmacy-commands';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(appRoutes),
    provideGreenLandShared(environment),
    provideCommandPalette(PHARMACY_PALETTE),
  ],
};
