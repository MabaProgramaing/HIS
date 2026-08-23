import { ChangeDetectionStrategy, Component } from '@angular/core';
import { AppShellLayoutComponent } from '@greenland/his-shared';

@Component({
  selector: 'his-inventory-home-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <p class="nav-placeholder">Inventory navigation</p>
      </div>
      <h1>Inventory</h1>
      <p>This module's features are not built yet -- this is the foundation shell.</p>
    </gl-app-shell-layout>
  `,
})
export class HomePage {}
