import { Component, computed, inject } from '@angular/core';
import { ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';

interface NavEntry {
  key: string;
  icon: string;
  routerLink: string;
  groupKey?: string;
}

@Component({
  selector: 'his-workflow-nav',
  imports: [ModuleNavComponent],
  template: `<gl-module-nav [items]="items()" />`,
})
export class WorkflowNavComponent {
  private readonly translate = inject(TranslateService);

  private readonly entries: NavEntry[] = [
    { key: 'nav.myInbox', icon: 'pi-inbox', routerLink: '/inbox', groupKey: 'nav.groupMyWork' },
    { key: 'nav.notifications', icon: 'pi-bell', routerLink: '/notifications' },
    { key: 'nav.delegations', icon: 'pi-user-plus', routerLink: '/delegations' },

    { key: 'nav.instances', icon: 'pi-sitemap', routerLink: '/instances', groupKey: 'nav.groupAdministration' },
    { key: 'nav.definitions', icon: 'pi-file-edit', routerLink: '/definitions' },
  ];

  protected readonly items = computed<ModuleNavItem[]>(() => {
    // Read inside the computed so switching language re-resolves every label.
    this.translate.currentLang();

    return this.entries.map((entry) => ({
      label: this.translate.instant(entry.key),
      icon: entry.icon,
      routerLink: entry.routerLink,
      group: entry.groupKey ? this.translate.instant(entry.groupKey) : undefined,
    }));
  });
}
