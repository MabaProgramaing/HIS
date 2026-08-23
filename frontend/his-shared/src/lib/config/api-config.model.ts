export interface GreenLandAppConfig {
  /** Base URL of the unified GreenLand HIS API, e.g. "https://his.greenland.com/api/v1". */
  apiBaseUrl: string;
  /** Root URL of the his-shell app, used for login redirects, e.g. "https://his.greenland.com". */
  shellUrl: string;
  /** This app's own module code, e.g. "emr" -- used for permission checks and the app switcher. */
  moduleCode: string;
  production: boolean;
  featureFlags?: Record<string, boolean>;
  /** PrimeUI Community/Commercial license key -- unset shows PrimeNG's own "unlicensed" banner, not a hard failure. See https://primeui.dev/licenses. */
  primeNgLicenseKey?: string;
}
