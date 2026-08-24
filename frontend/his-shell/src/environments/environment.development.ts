import type { ShellEnvironment } from './environment.model';

export const environment: ShellEnvironment = {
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
  },
};
