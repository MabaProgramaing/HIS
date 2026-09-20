import { ChangeDetectionStrategy, Component } from '@angular/core';
import { AppShellLayoutComponent, ReportsHubComponent } from '@greenland/his-shared';
import { TranslatePipe } from '@ngx-translate/core';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';

/** The reports hub (HIS-069): the pharmacy analytics and registers beside the inventory reports, one catalogue. */
@Component({
  selector: 'his-pharmacy-reports-hub-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, PharmacyNavComponent, ReportsHubComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="reports">
        <header class="reports__header">
          <div>
            <h1>{{ 'reports.title' | translate }}</h1>
            <p class="reports__subtitle">{{ 'reports.subtitle' | translate }}</p>
          </div>
        </header>
        <gl-reports-hub />
      </div>
    </gl-app-shell-layout>
  `,
  styles: [
    `
      @use '../shared/pharmacy-page' as page;

      .reports {
        @include page.shell;
      }

      .reports__header {
        @include page.page-header;
      }

      .reports__subtitle {
        @include page.page-subtitle;
      }
    `,
  ],
})
export class ReportsHubPage {}
