import type { ShellEnvironment } from './environment.model';
import { PRIME_NG_LICENSE_KEY } from '@greenland/his-shared';

export const environment: ShellEnvironment = {
  primeNgLicenseKey: PRIME_NG_LICENSE_KEY,
  apiBaseUrl: 'http://localhost:8080/api/v1',
  shellUrl: 'http://localhost:8080',
  moduleCode: 'shell',
  production: false,
  moduleUrls: {
    emr: 'http://localhost:8080/emr',
    billing: 'http://localhost:8080/billing',
    pharmacy: 'http://localhost:8080/pharmacy',
    lab: 'http://localhost:8080/lab',
    inventory: 'http://localhost:8080/inventory',
    hr: 'http://localhost:8080/hr',
  },
};
