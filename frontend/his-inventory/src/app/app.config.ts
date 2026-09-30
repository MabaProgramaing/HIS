import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideCommandPalette, provideGreenLandShared } from '@greenland/his-shared';
import { appRoutes } from './app.routes';
import { environment } from '../environments/environment';
import { INVENTORY_PALETTE } from './shared/inventory-commands';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(appRoutes),
    provideGreenLandShared(environment),
    provideCommandPalette(INVENTORY_PALETTE),
  ],
};
