import { ChangeDetectionStrategy, Component } from '@angular/core';
import { AppShellLayoutComponent } from '@greenland/his-shared';

@Component({
  selector: 'his-pharmacy-home-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <p class="nav-placeholder">Pharmacy navigation</p>
      </div>
      <h1>Pharmacy</h1>
      <p>This module's features are not built yet -- this is the foundation shell.</p>
    </gl-app-shell-layout>
  `,
})
export class HomePage {}
