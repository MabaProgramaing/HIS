import type { ShellEnvironment } from './environment.model';
import { PRIME_NG_LICENSE_KEY } from '@greenland/his-shared';

export const environment: ShellEnvironment = {
  primeNgLicenseKey: PRIME_NG_LICENSE_KEY,
  apiBaseUrl: 'http://localhost:8090/api/v1',
  shellUrl: 'http://localhost:8090',
  moduleCode: 'shell',
  production: false,
  moduleUrls: {
    emr: 'http://localhost:8090/emr',
    billing: 'http://localhost:8090/billing',
    pharmacy: 'http://localhost:8090/pharmacy',
    lab: 'http://localhost:8090/lab',
    inventory: 'http://localhost:8090/inventory',
    hr: 'http://localhost:8090/hr',
    workflow: 'http://localhost:8090/workflow',
  },
};
