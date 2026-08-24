import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MessageModule } from 'primeng/message';
import { AppShellLayoutComponent, ModuleNavComponent, ModuleNavItem } from '@greenland/his-shared';

@Component({
  selector: 'his-hr-home-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ModuleNavComponent, MessageModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <gl-module-nav [items]="navItems" />
      </div>
      <h1>Human Resources</h1>
      <p-message severity="info" icon="pi pi-info-circle" text="This module's features are not built yet -- this is the foundation shell." />
    </gl-app-shell-layout>
  `,
})
export class HomePage {
  protected readonly navItems: ModuleNavItem[] = [{ label: 'Home', icon: 'pi-home', routerLink: '/', exact: true }];
}
