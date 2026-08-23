import { InjectionToken } from '@angular/core';
import type { GreenLandAppConfig } from './api-config.model';

/** Each app provides this in its own app.config.ts, sourced from its environment.ts. */
export const GREENLAND_APP_CONFIG = new InjectionToken<GreenLandAppConfig>('GREENLAND_APP_CONFIG');
