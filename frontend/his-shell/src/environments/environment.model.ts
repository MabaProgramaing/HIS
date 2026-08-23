import type { GreenLandAppConfig } from '@greenland/his-shared';

export interface ShellEnvironment extends GreenLandAppConfig {
  moduleUrls: Record<string, string>;
}
