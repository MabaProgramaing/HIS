import { PRIME_NG_LICENSE_KEY, type GreenLandAppConfig } from '@greenland/his-shared';

export const environment: GreenLandAppConfig = {
  primeNgLicenseKey: PRIME_NG_LICENSE_KEY,
  apiBaseUrl: 'https://his.greenland.com/api/v1',
  shellUrl: 'https://his.greenland.com',
  moduleCode: 'inventory',
  production: true,
};
