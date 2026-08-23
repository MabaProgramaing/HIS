import type { ShellEnvironment } from './environment.model';

export const environment: ShellEnvironment = {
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
  },
};
