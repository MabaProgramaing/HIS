import type { ShellEnvironment } from './environment.model';
import { PRIME_NG_LICENSE_KEY } from '@greenland/his-shared';

export const environment: ShellEnvironment = {
  primeNgLicenseKey: PRIME_NG_LICENSE_KEY,
  apiBaseUrl: 'https://his.greenland.com/api/v1',
  shellUrl: 'https://his.greenland.com',
  moduleCode: 'shell',
  production: true,
  moduleUrls: {
    emr: 'https://his.greenland.com/emr',
    billing: 'https://his.greenland.com/billing',
    pharmacy: 'https://his.greenland.com/pharmacy',
    lab: 'https://his.greenland.com/lab',
    inventory: 'https://his.greenland.com/inventory',
    hr: 'https://his.greenland.com/hr',
    workflow: 'https://his.greenland.com/workflow',
  },
};
