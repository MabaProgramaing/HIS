import { Component } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';

@Component({
  selector: 'his-workflow-nav',
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items" />`,
})
export class WorkflowNavComponent {
  protected readonly items: ModuleNavItem[] = [
    { label: 'My Inbox', icon: 'pi-inbox', routerLink: '/inbox', group: 'My Work' },
    { label: 'Notifications', icon: 'pi-bell', routerLink: '/notifications' },
    { label: 'Delegations', icon: 'pi-user-plus', routerLink: '/delegations' },

    { label: 'Instances', icon: 'pi-sitemap', routerLink: '/instances', group: 'Administration' },
    { label: 'Definitions', icon: 'pi-file-edit', routerLink: '/definitions' },
  ];
}
