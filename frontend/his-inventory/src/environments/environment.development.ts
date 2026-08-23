import { PRIME_NG_LICENSE_KEY, type GreenLandAppConfig } from '@greenland/his-shared';

export const environment: GreenLandAppConfig = {
  primeNgLicenseKey: PRIME_NG_LICENSE_KEY,
  apiBaseUrl: 'http://localhost:8080/api/v1',
  shellUrl: 'http://localhost:8080',
  moduleCode: 'inventory',
  production: false,
};
