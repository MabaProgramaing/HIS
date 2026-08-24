import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';

@Component({
  selector: 'his-hr-nav',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items" />`,
})
export class HrNavComponent {
  protected readonly items: ModuleNavItem[] = [
    { group: 'Organization', label: 'Organizations', icon: 'pi-building', routerLink: '/organizations' },
    { label: 'Facilities', icon: 'pi-building-columns', routerLink: '/facilities' },
    { label: 'Org Units', icon: 'pi-sitemap', routerLink: '/org-units' },
    { label: 'Cost Centers', icon: 'pi-wallet', routerLink: '/cost-centers' },
    { group: 'Workforce', label: 'Job Master Data', icon: 'pi-tags', routerLink: '/job-master-data' },
    { label: 'Jobs', icon: 'pi-briefcase', routerLink: '/jobs' },
    { label: 'Workforce Plan', icon: 'pi-clipboard', routerLink: '/workforce-establishments' },
    { label: 'Positions', icon: 'pi-th-large', routerLink: '/positions' },
    { label: 'Employees', icon: 'pi-users', routerLink: '/employees' },
    { group: 'Employment Lifecycle', label: 'Contracts', icon: 'pi-file', routerLink: '/contracts' },
    { label: 'Onboarding', icon: 'pi-check-circle', routerLink: '/onboarding' },
    { label: 'Probation', icon: 'pi-hourglass', routerLink: '/probation' },
    { label: 'Documents', icon: 'pi-paperclip', routerLink: '/documents' },
    { label: 'Letters', icon: 'pi-envelope', routerLink: '/letters' },
    { group: 'Recruitment', label: 'Requisitions', icon: 'pi-megaphone', routerLink: '/requisitions' },
    { label: 'Candidates', icon: 'pi-user-plus', routerLink: '/candidates' },
    { label: 'Pipeline', icon: 'pi-compass', routerLink: '/applications' },
    { group: 'Credentialing', label: 'Credentials', icon: 'pi-id-card', routerLink: '/credentials' },
    { label: 'Privileging', icon: 'pi-verified', routerLink: '/privileges' },
    { label: 'OPPE', icon: 'pi-chart-bar', routerLink: '/oppe' },
    { label: 'FPPE', icon: 'pi-search', routerLink: '/fppe' },
    { label: 'Job Descriptions', icon: 'pi-file-edit', routerLink: '/job-descriptions' },
    { label: 'Competencies', icon: 'pi-bullseye', routerLink: '/competencies' },
  ];
}
