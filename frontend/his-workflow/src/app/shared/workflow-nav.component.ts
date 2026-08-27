import { Component } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';

@Component({
  selector: 'his-workflow-nav',
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items" />`,
})
export class WorkflowNavComponent {
  protected readonly items: ModuleNavItem[] = [
    { label: 'My Inbox', icon: 'pi-inbox', routerLink: '/inbox' },
    { label: 'Notifications', icon: 'pi-bell', routerLink: '/notifications' },
    { label: 'Instances', icon: 'pi-sitemap', routerLink: '/instances' },
    { label: 'Definitions', icon: 'pi-file-edit', routerLink: '/definitions' },
    { label: 'Delegations', icon: 'pi-user-plus', routerLink: '/delegations' },
  ];
}
