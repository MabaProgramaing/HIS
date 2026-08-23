import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ShellSidebarLayoutComponent } from '@greenland/his-shared';

/** Parent route component for every authenticated shell page (launcher, security, admin/*) -- wraps them in the persistent sidebar. */
@Component({
  selector: 'his-shell-layout-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, ShellSidebarLayoutComponent],
  template: `
    <gl-shell-sidebar-layout>
      <router-outlet />
    </gl-shell-sidebar-layout>
  `,
})
export class ShellLayoutPage {}
