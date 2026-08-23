import { Injectable, inject } from '@angular/core';
import { GREENLAND_APP_CONFIG } from './api-config.token';

@Injectable({ providedIn: 'root' })
export class ApiConfigService {
  private readonly config = inject(GREENLAND_APP_CONFIG);

  get apiBaseUrl(): string {
    return this.config.apiBaseUrl;
  }

  get shellUrl(): string {
    return this.config.shellUrl;
  }

  get moduleCode(): string {
    return this.config.moduleCode;
  }

  get production(): boolean {
    return this.config.production;
  }

  isFeatureEnabled(flag: string): boolean {
    return this.config.featureFlags?.[flag] ?? false;
  }
}
